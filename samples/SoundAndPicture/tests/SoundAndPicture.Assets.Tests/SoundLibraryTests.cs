using System;
using System.Collections.Generic;
using System.IO;
using SilverAssertions;
using SoundAndPicture.Assets;
using Xunit;

namespace SoundAndPicture.Assets.Tests;

/// <summary>
/// The sound files beside the assembly, found by their file names, what the backend serves them with, and the
/// properties of the files the frontend relies on (the moving sound loops without a seam, the effects are mono).
/// </summary>
public class SoundLibraryTests
{
    private static readonly SoundLibrary Library = new SoundLibrary();

    [Fact]
    public void EffectNames_lists_every_short_sound_by_its_lower_case_file_name()
        => Library.EffectNames.Should().Equal("chime.flac", "hit.flac", "hum.flac", "tick.flac");

    [Fact]
    public void TrackNames_lists_every_track_by_its_lower_case_file_name()
        => Library.TrackNames.Should().Equal("music.ogg");

    [Fact]
    public void GetTrack_hands_out_an_ogg_file_as_audio_ogg_with_a_strong_entity_tag()
    {
        //Arrange
        SoundFile music = Library.GetTrack("Music.OGG");

        //Act
        byte[] start = new byte[4];
        using (FileStream stream = File.OpenRead(music.Path))
        {
            stream.ReadExactly(start);
        }

        //Assert
        music.Name.Should().Be("music.ogg");
        music.ContentType.Should().Be("audio/ogg");
        music.Length.Should().Be(new FileInfo(music.Path).Length);
        music.ETag.Should().StartWith("\"");
        music.ETag.Should().EndWith("\"");
        music.ETag.Length.Should().Be(66);
        // An Ogg file starts with the capture pattern "OggS".
        System.Text.Encoding.ASCII.GetString(start).Should().Be("OggS");
    }

    [Fact]
    public void GetEffect_hands_out_a_flac_file_as_audio_flac()
        => Library.GetEffect("HIT.flac").ContentType.Should().Be("audio/flac");

    [Fact]
    public void GetEffect_and_GetTrack_answer_null_for_a_name_that_is_not_a_sound_of_their_set()
    {
        //Arrange
        string[] names = { "no-such-sound.flac", "SOUND-FILES.txt", "music.ogg", "../tracks/music.ogg", null };

        //Act
        bool any = false;
        foreach (string name in names) any |= Library.GetEffect(name) != null;
        any |= Library.GetTrack("hit.flac") != null;

        //Assert
        any.Should().BeFalse();
    }

    [Fact]
    public void Entity_tags_differ_between_files_and_stay_the_same_for_one_file()
    {
        //Arrange
        SoundLibrary another = new SoundLibrary();

        //Act
        string first = Library.GetEffect("hit.flac").ETag;
        string again = another.GetEffect("hit.flac").ETag;
        string other = Library.GetEffect("chime.flac").ETag;

        //Assert
        again.Should().Be(first);
        other.Should().NotBe(first);
    }

    [Fact]
    public void ContentTypeOf_knows_the_two_sound_formats_of_the_sample_and_nothing_else()
    {
        //Arrange
        string[] paths = { "a.ogg", "b.FLAC", "c.wav", "d.txt", "e" };

        //Act
        List<string> types = new List<string>();
        foreach (string path in paths) types.Add(SoundLibrary.ContentTypeOf(path));

        //Assert
        types.Should().Equal("audio/ogg", "audio/flac", null, null, null);
    }

    [Fact]
    public void Every_effect_is_mono_48_kHz_and_as_long_as_its_recipe_says()
    {
        //Arrange
        string[] names = { "hit.flac", "chime.flac", "tick.flac", "hum.flac" };

        //Act
        List<string> found = new List<string>();
        foreach (string name in names)
        {
            (int rate, int channels, long samples) = ReadFlacStreamInfo(Library.GetEffect(name).Path);
            found.Add(name + " " + rate + " " + channels + " " + samples);
        }

        //Assert
        found.Should().Equal("hit.flac 48000 1 14400", "chime.flac 48000 1 57600", "tick.flac 48000 1 1920", "hum.flac 48000 1 96000");
    }

    [Fact]
    public void The_moving_sound_holds_whole_periods_of_every_part_so_it_loops_without_a_seam()
    {
        //Arrange
        (int rate, _, long samples) = ReadFlacStreamInfo(Library.GetEffect("hum.flac").Path);
        double seconds = samples / (double)rate;
        // The recipe's frequencies: the 2 Hz swell and the harmonics of 110 Hz.
        double[] frequencies = { 2.0, 110.0, 220.0, 330.0, 440.0, 550.0 };

        //Act
        List<double> fractions = new List<double>();
        foreach (double frequency in frequencies)
        {
            double periods = frequency * seconds;
            fractions.Add(Math.Abs(periods - Math.Round(periods)));
        }

        //Assert
        seconds.Should().Be(2.0);
        fractions.Should().OnlyContain(f => f < 1e-9);
    }

    [Fact]
    public void A_missing_folder_is_reported_with_what_to_do()
    {
        //Arrange
        string folder = Path.Combine(Path.GetTempPath(), "soundandpicture-no-such-folder-" + Guid.NewGuid().ToString("N"));

        //Act
        Action act = () => _ = new SoundLibrary(folder);

        //Assert
        act.Should().Throw<DirectoryNotFoundException>().WithMessage("*SoundAndPicture.Assets project copies Sounds/*");
    }

    /// <summary>
    /// The sample rate, the channel count and the total number of samples of a FLAC file, from its STREAMINFO block
    /// (the first metadata block after the "fLaC" marker: 2 + 2 bytes of block sizes, 3 + 3 bytes of frame sizes, then
    /// 20 bits of sample rate, 3 bits of channels minus one, 5 bits of bits per sample minus one and 36 bits of total
    /// samples).
    /// </summary>
    private static (int Rate, int Channels, long Samples) ReadFlacStreamInfo(string path)
    {
        byte[] head = new byte[4 + 4 + 34];
        using (FileStream stream = File.OpenRead(path))
        {
            stream.ReadExactly(head);
        }

        System.Text.Encoding.ASCII.GetString(head, 0, 4).Should().Be("fLaC");
        (head[4] & 0x7F).Should().Be(0);
        int at = 8 + 10;
        long bits = 0;
        for (int i = 0; i < 8; i++) bits = (bits << 8) | head[at + i];
        int rate = (int)((bits >> 44) & 0xFFFFF);
        int channels = (int)((bits >> 41) & 0x7) + 1;
        long samples = bits & 0xFFFFFFFFFL;
        return (rate, channels, samples);
    }
}
