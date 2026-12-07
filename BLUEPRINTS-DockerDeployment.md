# CodeBrix.WebPlatform Blueprints: Docker deployment

These recipes cover running a CodeBrix.WebPlatform application in Docker,
end to end, as the WorkSite sample does it: the ASP.NET Core backend, which
also serves the built frontend, in one container, and PostgreSQL in another,
started together with Docker Compose. The file opens with the whole
deployment in one recipe - one command of the build program takes a fresh
clone to a site answering over HTTPS, and another stops it - and then takes
every step apart: checking for Docker and Compose before anything else, the
settings file `.env` created with random secrets from a committed example,
the ASP.NET Core development certificate exported for the container, the
image built from the published backend rather than from source, and the
Compose file itself - a database that is private to the network, keeps its
data in a volume and reports when it is healthy, a backend that waits for it,
takes all of its settings as environment variables and serves HTTPS with a
mounted certificate - and, as a pattern no sample carries, a cache container
beside them. The last recipes are
about living with the deployment: waiting for the site with a probe that
trusts exactly one certificate, reading the web container's logs, upgrading
with the schema migrated and the data kept, and running the backend without
any containers at all.

Reach for this file when you deploy an application for the first time, when
you add a service or a setting to the Compose file, when the containers start
but the site does not answer, or when you change the backend and want the
running site to follow without losing its data. Plain `docker compose` works
as well as the build program once the publish folder is prepared, provided
both the Compose file and the settings file are named, as the first recipe
shows.

Blocks introduced by `// Pattern` show a technique no application in this
repository demonstrates; they are illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Deploy the application as two containers, end to end](#deploy-the-application-as-two-containers-end-to-end)
- [Check for Docker and Compose before any container work](#check-for-docker-and-compose-before-any-container-work)
- [Create the settings file with random secrets from a committed example](#create-the-settings-file-with-random-secrets-from-a-committed-example)
- [Export the HTTPS development certificate for a container](#export-the-https-development-certificate-for-a-container)
- [Package the published backend, with its built frontend, as a container image](#package-the-published-backend-with-its-built-frontend-as-a-container-image)
- [Run the backend and its database with Docker Compose, secrets from the settings file](#run-the-backend-and-its-database-with-docker-compose-secrets-from-the-settings-file)
- [Keep the database private, durable and health-checked in Compose](#keep-the-database-private-durable-and-health-checked-in-compose)
- [Start the backend only after PostgreSQL is healthy, and keep both running](#start-the-backend-only-after-postgresql-is-healthy-and-keep-both-running)
- [Configure the containerized backend through environment variables](#configure-the-containerized-backend-through-environment-variables)
- [Serve HTTPS from the container with a mounted certificate](#serve-https-from-the-container-with-a-mounted-certificate)
- [Run Redis beside the backend in Docker Compose](#run-redis-beside-the-backend-in-docker-compose)
- [Wait for the deployed site with a probe that trusts exactly one certificate](#wait-for-the-deployed-site-with-a-probe-that-trusts-exactly-one-certificate)
- [Read the web container's logs when something goes wrong](#read-the-web-containers-logs-when-something-goes-wrong)
- [Upgrade a running deployment, schema included](#upgrade-a-running-deployment-schema-included)
- [Run the backend and the database without the containers](#run-the-backend-and-the-database-without-the-containers)

## Related blueprints

- [BLUEPRINTS-ProjectLayoutAndBuild.md](BLUEPRINTS-ProjectLayoutAndBuild.md) - the build program whose run and stop commands drive the containers
- [BLUEPRINTS-DeploymentAndSize.md](BLUEPRINTS-DeploymentAndSize.md) - the release build and the notices file the image carries
- [BLUEPRINTS-PostgreSqlDataAccess.md](BLUEPRINTS-PostgreSqlDataAccess.md) - the database the backend creates, migrates and seeds on start
- [BLUEPRINTS-BackendDataAndServices.md](BLUEPRINTS-BackendDataAndServices.md) - the configuration classes the environment variables bind to
- [BLUEPRINTS-RedisCaching.md](BLUEPRINTS-RedisCaching.md) - the backend side of the cache container
- [BLUEPRINTS-SecurityAndAuth.md](BLUEPRINTS-SecurityAndAuth.md) - the signing key, HTTPS and the security headers the deployed backend sends
- [BLUEPRINTS-Testing-DatabaseContainers.md](BLUEPRINTS-Testing-DatabaseContainers.md) - the throw-away database containers the backend tests start
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - deployment topics no sample shows yet: a production certificate and proxy, a registry, secrets, backups

---

## The whole deployment

### Deploy the application as two containers, end to end

**When you want this.** You want the whole picture before the details: what
happens, in what order, from a fresh clone to a site answering on
`https://localhost:<port>/`, what each piece is for, and one command that
does all of it - and one that stops it again. The recipes after this one
take each step apart.

**The shape.** One command of the build program, `run`, does all of it. In
order: (1) check that Docker with Compose is installed and the engine
answers; (2) create `.env` from `.env.example` with random secrets when it is
missing; (3) export the ASP.NET Core development certificate to a `.pfx`
outside the repository when it is missing, and refuse an expired one; (4)
build the frontend into the backend project's `frontend-built/` (skipped with
`--skip-build`); (5) `dotnet publish` the backend into an EMPTY
`artifacts/publish`, which carries `frontend-built/` along; (6)
`docker compose up --build --detach` with the sample's own Compose file and
`.env`: Compose builds the web image from the publish folder, starts
PostgreSQL, waits for its health check, then starts the web container; (7)
the backend, on its own start, creates the application database, applies
the schema scripts and seeds the demo account; (8) the build program polls
`/api/health` over HTTPS, trusting exactly the exported certificate, and
prints the address, or the web container's last log lines on failure.
`stop` runs `docker compose down` and keeps the database volume.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    /// <summary>
    /// <c>run</c>: builds everything, starts the two containers, waits for the site and prints
    /// its address. Creates <c>.env</c> and exports the certificate first when they are missing.
    /// </summary>
    /// <param name="skipBuild">Use what is already in the backend project's frontend-built
    /// folder instead of rebuilding the frontend.</param>
    /// <param name="cancellationToken">Stops the run.</param>
    /// <returns>The site's address.</returns>
    /// <exception cref="BuilderException">Something is missing or a step failed.</exception>
    public async Task<string> RunAsync(bool skipBuild = false, CancellationToken cancellationToken = default)
    {
        Require(await _prerequisites.CheckContainersAsync(cancellationToken).ConfigureAwait(false));
        CreateEnvFile();
        var settings = LoadSettings(requireCertificateFile: false);
        if (!File.Exists(settings["WORKSITE_CERT_FILE"]))
        {
            await _certificate.ExportAsync(settings["WORKSITE_CERT_FILE"], settings["WORKSITE_CERT_PASSWORD"], cancellationToken).ConfigureAwait(false);
            _runner.Say($"Exported the HTTPS development certificate to {settings["WORKSITE_CERT_FILE"]}");
        }

        var (thumbprint, subject, notAfter) = DevCertificateStep.Inspect(settings["WORKSITE_CERT_FILE"], settings["WORKSITE_CERT_PASSWORD"]);
        if (notAfter < DateTime.Now)
        {
            throw new BuilderException($"The HTTPS development certificate ({subject}) expired on {notAfter:yyyy-MM-dd}. Renew it with `dotnet dev-certs https --clean`, `dotnet dev-certs https --trust`, then `WorkSite.BuildFrontend cert`.");
        }

        if (!skipBuild)
        {
            await BuildAsync(cancellationToken).ConfigureAwait(false);
        }

        await _containers.PublishBackendAsync(cancellationToken).ConfigureAwait(false);
        await _containers.UpAsync(cancellationToken).ConfigureAwait(false);
        var port = int.TryParse(settings.GetValueOrDefault("WORKSITE_HTTPS_PORT"), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 8443;
        _runner.Say("Waiting for the site to answer ...");
        if (!await ContainerStep.WaitUntilHealthyAsync(port, thumbprint, TimeSpan.FromSeconds(90), cancellationToken).ConfigureAwait(false))
        {
            throw new BuilderException("The containers started but the site did not answer. The web container's last log lines:" + Environment.NewLine
                + ToolRunner.Tail(await _containers.WebLogsAsync(cancellationToken: cancellationToken).ConfigureAwait(false), 40));
        }

        var address = $"https://localhost:{port}/";
        _runner.Say(string.Empty);
        _runner.Say($"WorkSite is running: {address}");
        if (string.Equals(settings.GetValueOrDefault("WORKSITE_DEMO_ENABLED"), "true", StringComparison.OrdinalIgnoreCase))
        {
            _runner.Say($"Demo account: username '{settings.GetValueOrDefault("WORKSITE_DEMO_USERNAME", "demo")}', password in {_paths.EnvFile} (WORKSITE_DEMO_PASSWORD).");
        }

        _runner.Say("Stop it with `WorkSite.BuildFrontend stop` (the database is kept).");
        return address;
    }
```

`stop` checks Docker again and needs `.env`, because Compose reads it for the
`${...}` values even when it only removes the containers:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        Require(await _prerequisites.CheckContainersAsync(cancellationToken).ConfigureAwait(false));
        if (!File.Exists(_paths.EnvFile))
        {
            throw new BuilderException($"{_paths.EnvFile} does not exist, so there is nothing of ours to stop.");
        }

        await _containers.DownAsync(cancellationToken).ConfigureAwait(false);
        _runner.Say("The WorkSite containers are stopped and removed. The database volume was kept.");
    }
```

The files that describe the containers:

```dockerfile
# From CodeBrix.WebPlatform/samples/WorkSite/docker/Dockerfile
# The WorkSite web application: the ASP.NET Core backend, which also serves the built frontend
# (the static files in frontend-built/, which publishing carries along). The build context is the
# published application (samples/WorkSite/artifacts/publish), which `WorkSite.BuildFrontend run`
# prepares. WORKDIR is the content root, where the backend looks for frontend-built/.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY . .
USER $APP_UID
ENTRYPOINT ["dotnet", "WorkSite.Api.dll"]
```

```yaml
# From CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
# The two containers of the WorkSite demo. Start and stop them with
# `WorkSite.BuildFrontend run` and `WorkSite.BuildFrontend stop` (samples/WorkSite/build), which also build
# what the web container needs. Once that has been done, plain Docker Compose works too, from samples/WorkSite and
# naming both files: `docker compose --file docker/compose.yaml --env-file .env up --build --detach`.
# Every value marked ${...} comes from samples/WorkSite/.env (see .env.example).
name: worksite

services:
```

The MAINTAINER-README states the same flow for the person running it:

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
From samples/WorkSite:

    dotnet run --project build/WorkSite.BuildFrontend -- check
    dotnet run --project build/WorkSite.BuildFrontend -- run
    dotnet run --project build/WorkSite.BuildFrontend -- stop

`check` reports each prerequisite and where dx, wasm-bindgen, Tailwind,
wasm-opt and the libgit2 library dx needs to start come from (the packages);
it starts dx once to prove it starts. `run` creates .env with random secrets
if it is missing, exports the development certificate for the web container if that
has not been done, checks the prerequisites, materializes the frontend
(builds the backend, generates the frontend's client code from it, writes
the platform's shared crate and crates and the cargo configuration), builds
the frontend into the backend project's frontend-built/ with the notices,
publishes the backend (which carries frontend-built/ along), builds the web
image, starts the two containers, waits for the site
to answer and prints its address. `stop` removes the containers and keeps the
database volume. Nothing ever deletes the database volume by itself; to start
from an empty database, remove the `worksite_worksite-db` volume with Docker
yourself.
```

**Watch for.**
- There is ONE image stage: the image is not built from source. The .NET SDK
  never enters the image; `dotnet publish` runs on the developer's machine
  and the image copies its output onto the ASP.NET Core runtime image. What
  goes into the image is exactly the publish folder: the backend's
  assemblies, `appsettings.json`, and `frontend-built/` with the site and
  the notices it serves.
- Nothing in the image is secret. The connection string, signing key,
  certificate password and demo password reach the container only as
  environment variables from `.env`, and the certificate only as a
  read-only mount.
- The backend makes its own database ready on every start (create, migrate,
  seed). Compose only has to start PostgreSQL first; nobody runs SQL by hand.
- The order matters: frontend build, then publish, then image. A publish
  that runs before the frontend build ships the previous site.
- The build program's MAINTAINER-README rule "NO SHELL SCRIPTS" is why every
  step is a .NET program: it works the same on Windows, macOS and Linux.
- `--skip-build` reuses what is already in `frontend-built/`.
- Once `run` has prepared the publish folder, plain Docker Compose works too,
  from the sample folder and naming both files, as the Compose file's header
  says: `docker compose --file docker/compose.yaml --env-file .env up --build
  --detach`. Always name `--env-file .env` as the header does: the settings
  file is in the sample folder, not beside the Compose file in `docker/`.

**See also.** "Wait for the deployed site with a probe that trusts exactly
one certificate"; "Run the backend and its database with Docker Compose,
secrets from the settings file"; "Give the build program a command line with
clear exit codes" in BLUEPRINTS-ProjectLayoutAndBuild.md.

## Before the first container

### Check for Docker and Compose before any container work

**When you want this.** A deployment command that fails in the first second
with a sentence the user can act on, rather than halfway through with a
Compose error.

**The shape.** Two probes through the small process runner, neither of which
change anything: `docker compose version` (is the CLI there, and has it the
Compose plugin?), then `docker info --format {{.ServerVersion}}` (does the
engine answer, and may this user use it?). Each failure is one problem
sentence; `run` and `stop` turn a non-empty list into one error, and `check`
prints them beside the frontend's own prerequisites.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/Prerequisites.cs
    /// <summary>
    /// Checks what running the containers needs: Docker with Compose, and a running engine.
    /// </summary>
    /// <param name="cancellationToken">Cancels the probes.</param>
    /// <returns>The problems found; empty when everything is in place.</returns>
    public async Task<IReadOnlyList<string>> CheckContainersAsync(CancellationToken cancellationToken = default)
    {
        var problems = new List<string>();
        var compose = await _runner.RunAsync("docker", new[] { "compose", "version" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (compose.NotFound)
        {
            problems.Add("docker was not found. Install Docker (Docker Engine on Linux, Docker Desktop on Windows and macOS).");
        }
        else if (!compose.Succeeded)
        {
            problems.Add("`docker compose` is not available. Install the Docker Compose plugin.");
        }
        else
        {
            var info = await _runner.RunAsync("docker", new[] { "info", "--format", "{{.ServerVersion}}" }, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!info.Succeeded)
            {
                problems.Add("The Docker engine is not running, or this user may not use it.");
            }
        }

        return problems;
    }
```

**Watch for.**
- `NotFound` (the program is not on PATH) and "ran but failed" are told
  apart, so the message says "install Docker" or "install the Compose
  plugin" correctly.
- "The engine is not running, or this user may not use it" covers the Linux
  case of a user outside the `docker` group: the CLI exists, `docker info`
  fails.
- The build program installs nothing (MAINTAINER-README, BUILDING AND
  RUNNING THE SAMPLE): it only reports.

**See also.** "Check the machine before slow work, and add checks of your
own" in BLUEPRINTS-ProjectLayoutAndBuild.md, where `check` prints these
problems beside the frontend's prerequisites.

### Create the settings file with random secrets from a committed example

**When you want this.** The containers need passwords and a signing key, and
none of them may be in the repository. A committed `.env.example` documents
every setting with no values; the build program makes the real `.env` (which
git ignores) with random secrets on first run, so a new developer has
nothing to fill in.

**The shape.** `EnvFile.CreateFromExample` copies the example line by line:
an empty value gets a random secret (length by key), the certificate path
gets its default outside the repository, everything else is kept. `Parse` and
`MissingKeys` read the file back and say which required settings are empty.
An existing `.env` is never changed.

**Code.**

```bash
# From CodeBrix.WebPlatform/samples/WorkSite/.env.example
# Settings for the two WorkSite containers. Copy to `.env` (git ignores it) and fill in, or let
# `WorkSite.BuildFrontend env` (samples/WorkSite/build) create `.env` with random secrets.
# Never commit real values.

# Password of the PostgreSQL user the application connects as.
WORKSITE_DB_PASSWORD=

# Key that signs the sign-in tokens. At least 32 random characters.
WORKSITE_JWT_SIGNING_KEY=

# The HTTPS development certificate (`dotnet dev-certs https`), exported as a .pfx file by
# `WorkSite.BuildFrontend cert`: the file's full path on this machine, and the password protecting it.
WORKSITE_CERT_FILE=
WORKSITE_CERT_PASSWORD=

# The port the site listens on: https://localhost:<port>
WORKSITE_HTTPS_PORT=8443

# Demo account with sample clients, projects and hours, created when the database is first set up.
WORKSITE_DEMO_ENABLED=true
WORKSITE_DEMO_USERNAME=demo
WORKSITE_DEMO_PASSWORD=
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/EnvFile.cs
    public static string CreateFromExample(string exampleText, string certificateFile)
    {
        var builder = new StringBuilder();
        foreach (var raw in (exampleText ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n'))
        {
            var line = raw.TrimEnd();
            var equals = line.IndexOf('=', StringComparison.Ordinal);
            if (line.Length > 0 && line[0] != '#' && equals > 0 && line.Substring(equals + 1).Trim().Length == 0)
            {
                var key = line.Substring(0, equals).Trim();
                var value = key switch
                {
                    "WORKSITE_CERT_FILE" => certificateFile,
                    "WORKSITE_JWT_SIGNING_KEY" => RandomSecret(48),
                    "WORKSITE_DEMO_PASSWORD" => RandomSecret(12),
                    _ when key.EndsWith("_PASSWORD", StringComparison.Ordinal) => RandomSecret(24),
                    _ => string.Empty,
                };
                line = key + "=" + value;
            }

            builder.Append(line).Append('\n');
        }

        return builder.ToString();
    }

    /// <summary>
    /// Creates a random secret of letters and digits (no characters that need quoting in a
    /// <c>.env</c> file, a connection string or a shell).
    /// </summary>
    /// <param name="length">The number of characters.</param>
    public static string RandomSecret(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        return RandomNumberGenerator.GetString(alphabet, length);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Builder.cs
    public bool CreateEnvFile()
    {
        if (File.Exists(_paths.EnvFile))
        {
            _runner.Say($"{_paths.EnvFile} already exists; it was not changed.");
            return false;
        }

        File.WriteAllText(_paths.EnvFile, EnvFile.CreateFromExample(File.ReadAllText(_paths.EnvExampleFile), BuilderPaths.DefaultCertificateFile));
        _runner.Say($"Created {_paths.EnvFile} with random secrets (git ignores this file). The demo account's password is in it.");
        return true;
    }
```

**Watch for.**
- The alphabet leaves out look-alike characters and anything that would
  need quoting in a `.env` file, a connection string or a shell.
- `RandomNumberGenerator.GetString` is the cryptographic generator; never
  use `Random` for secrets.
- Name `.env` (and the build's `artifacts/` folder) in `.gitignore`; the
  MAINTAINER-README lists them under GIT as never committed.
- The tests check the lengths, that two runs give different secrets, and
  that the secret uses only letters and digits.

### Export the HTTPS development certificate for a container

**When you want this.** The containerized backend should serve HTTPS with a
certificate the developer's browsers already trust: the ASP.NET Core
development certificate. The container cannot reach the machine's
certificate store, so the build program exports it to a password-protected
`.pfx` file outside the repository and Compose mounts that file.

**The shape.** `DevCertificateStep.ExportAsync` runs
`dotnet dev-certs https --export-path ... --password ... --format Pfx`;
`Inspect` opens the file and returns the SHA-256 thumbprint, subject and
expiry, which `run` uses to refuse an expired certificate and to recognise
the server when it waits for it.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/DevCertificateStep.cs
        var result = await _runner.RunAsync(
            "dotnet",
            new[] { "dev-certs", "https", "--export-path", file, "--password", password, "--format", "Pfx" },
            echo: false,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded || !File.Exists(file))
        {
            throw new BuilderException(
                "The HTTPS development certificate could not be exported:" + Environment.NewLine + ToolRunner.Tail(result.Output, 10) + Environment.NewLine
                + "Create and trust one with: dotnet dev-certs https --trust");
        }

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // The web container runs as an unprivileged user that is not this user, so the file
            // must be world-readable to be usable through the bind mount. The private key inside
            // is encrypted with the password.
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/DevCertificateStep.cs
    public static (string Thumbprint, string Subject, DateTime NotAfter) Inspect(string file, string password)
    {
        if (string.IsNullOrWhiteSpace(file) || !File.Exists(file))
        {
            throw new BuilderException($"The certificate file '{file}' does not exist. Run `WorkSite.BuildFrontend cert`.");
        }

        try
        {
            using var certificate = X509CertificateLoader.LoadPkcs12FromFile(file, password);
            return (certificate.GetCertHashString(HashAlgorithmName.SHA256), certificate.Subject, certificate.NotAfter);
        }
        catch (CryptographicException exception)
        {
            throw new BuilderException($"The certificate file '{file}' could not be opened with the password in .env. Run `WorkSite.BuildFrontend cert` to export it again.", exception);
        }
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/BuilderPaths.cs
    /// <summary>The default place the development certificate is exported to: a folder in the
    /// user's home directory, outside the repository.</summary>
    public static string DefaultCertificateFile
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aspnet", "https", "worksite-dev.pfx");
```

**Watch for.**
- The step never changes what the machine trusts; trusting is the
  developer's own `dotnet dev-certs https --trust`, once.
- An expired certificate is refused by `run` with the three commands that
  renew it.
- On Linux and macOS the file is made world-readable because the container's
  user is not the developer; the private key inside stays encrypted with the
  password.

## The image

### Package the published backend, with its built frontend, as a container image

**When you want this.** Shipping the application as one container: the
ASP.NET Core backend serving both the API and the built frontend.

**The shape.** The image's build context is the PUBLISHED backend, not the
source tree. The Backend package's build targets copy `frontend-built/` into
the publish output, so the site travels with it. The working folder of the
container is the content root, which is where the backend looks for
`frontend-built/`.

**Code.**

```dockerfile
# From CodeBrix.WebPlatform/samples/WorkSite/docker/Dockerfile
# The WorkSite web application: the ASP.NET Core backend, which also serves the built frontend
# (the static files in frontend-built/, which publishing carries along). The build context is the
# published application (samples/WorkSite/artifacts/publish), which `WorkSite.BuildFrontend run`
# prepares. WORKDIR is the content root, where the backend looks for frontend-built/.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY . .
USER $APP_UID
ENTRYPOINT ["dotnet", "WorkSite.Api.dll"]
```

The build program publishes into an EMPTY folder, then checks that the site
came along:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/ContainerStep.cs
    public async Task PublishBackendAsync(CancellationToken cancellationToken = default)
    {
        if (Directory.Exists(_paths.PublishDirectory))
        {
            Directory.Delete(_paths.PublishDirectory, recursive: true);
        }

        _runner.Say("Publishing the backend ...");
        var result = await _runner.RunAsync(
            "dotnet",
            new[] { "publish", _paths.ApiProject, "--configuration", "Release", "--output", _paths.PublishDirectory, "--nologo", "--verbosity", "quiet" },
            _paths.Layout.Root,
            echo: false,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded || !File.Exists(Path.Combine(_paths.PublishDirectory, "WorkSite.Api.dll")))
        {
            throw new BuilderException("Publishing the backend failed:" + Environment.NewLine + ToolRunner.Tail(result.Output, 40));
        }

        var builtFolder = CodeBrix.WebPlatform.Core.Applications.BuiltFrontend.FolderName;
        if (!File.Exists(Path.Combine(_paths.PublishDirectory, builtFolder, "index.html")))
        {
            throw new BuilderException($"The published backend has no {builtFolder}/index.html; the frontend was not built into it.");
        }
    }
```

**Watch for.**
- Build the frontend BEFORE publishing the backend: what is copied is what
  `frontend-built/` holds at that moment.
- `dotnet publish` does not remove stale files from an existing publish
  folder; delete it first, as here.
- A backend started from another folder than its publish folder has that
  other folder as its content root and serves no frontend (ASP.NET Core's
  usual rule). `WORKDIR /app` plus a relative `dotnet WorkSite.Api.dll`
  avoids that.
- `USER $APP_UID` runs as the image's unprivileged user; that is why the
  exported certificate must be readable by others.
- The backend project needs nothing in its `.csproj` for the copy; the
  Backend package's targets do it (AGENT-README, PUBLISHING).

**See also.** AGENT-README.txt, THE BUILT FRONTEND FOLDER AND wwwroot/
(PUBLISHING).

## The Compose services

### Run the backend and its database with Docker Compose, secrets from the settings file

**When you want this.** Running the whole application locally the way it
would run in production: the web container, PostgreSQL beside it, HTTPS, and
every secret supplied from outside the repository.

**The shape.** Two services on a private network. The database publishes no
port to the host, has a health check, and keeps its data in a named volume.
The web service is built from the publish folder, waits for the database to
be healthy, runs as Production with Kestrel's certificate from the mounted
`.pfx`, gets its connection string, signing key and demo settings as ASP.NET
Core configuration through `__` environment variables, and listens on
localhost only. Every `${...}` comes from `.env`; `:?` makes Compose refuse
to start without the value.

**Code.**

```yaml
# Adapted from CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
name: worksite

services:
  db:
    image: postgres:...
    restart: unless-stopped
    environment:
      POSTGRES_USER: worksite
      POSTGRES_PASSWORD: ${WORKSITE_DB_PASSWORD:?set WORKSITE_DB_PASSWORD in .env}
      POSTGRES_DB: postgres
    volumes:
      - worksite-db:/var/lib/postgresql
    # Nothing is published to the host: only the web container, on the private network below,
    # can reach the database.
    networks: [worksite]
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U worksite -d postgres"]
      interval: 3s
      timeout: 3s
      retries: 20

  web:
    image: worksite-web:local
    build:
      context: ../artifacts/publish
      dockerfile: ../../docker/Dockerfile
    restart: unless-stopped
    depends_on:
      db:
        condition: service_healthy
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_URLS: https://+:8443
      ASPNETCORE_Kestrel__Certificates__Default__Path: /https/worksite-dev.pfx
      ASPNETCORE_Kestrel__Certificates__Default__Password: ${WORKSITE_CERT_PASSWORD:?set WORKSITE_CERT_PASSWORD in .env}
      ConnectionStrings__WorkSite: Host=db;Port=5432;Database=worksite;Username=worksite;Password=${WORKSITE_DB_PASSWORD};SSL Mode=Disable
      Jwt__SigningKey: ${WORKSITE_JWT_SIGNING_KEY:?set WORKSITE_JWT_SIGNING_KEY in .env}
      Demo__Enabled: ${WORKSITE_DEMO_ENABLED:-false}
      Demo__Username: ${WORKSITE_DEMO_USERNAME:-demo}
      Demo__Password: ${WORKSITE_DEMO_PASSWORD:-}
    volumes:
      - ${WORKSITE_CERT_FILE:?set WORKSITE_CERT_FILE in .env}:/https/worksite-dev.pfx:ro
    ports:
      - "127.0.0.1:${WORKSITE_HTTPS_PORT:-8443}:8443"
    networks: [worksite]

volumes:
  worksite-db:

networks:
  worksite:
```

The build program always names the Compose file and the settings file, so
`docker compose` never picks up another project's:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/ContainerStep.cs
    public IReadOnlyList<string> ComposeArguments(params string[] command)
    {
        var arguments = new List<string> { "compose", "--file", _paths.ComposeFile, "--env-file", _paths.EnvFile };
        arguments.AddRange(command);
        return arguments;
    }
```

**Watch for.**
- The connection string's database (`worksite`) is not the one Postgres
  creates (`postgres`): the application creates its own database on first
  start (see "Version the database schema with embedded SQL scripts
  applied at start-up" in BLUEPRINTS-PostgreSqlDataAccess.md).
- `docker compose down` (the `stop` command) keeps the volume; nothing in the
  sample ever deletes it. To start from an empty database, remove the
  `worksite_worksite-db` volume with Docker yourself.
- Pin the image's major version; a test refuses `postgres:latest` (see
  "Guard the application's own rules with ordinary tests" in
  BLUEPRINTS-Testing-BuildProgramAndFrontend.md).
- The certificate is mounted read-only.
- The recipes that follow take the services apart: "Keep the database
  private, durable and health-checked in Compose", "Start the backend only
  after PostgreSQL is healthy, and keep both running", "Configure the
  containerized backend through environment variables" and "Serve HTTPS from
  the container with a mounted certificate".

### Keep the database private, durable and health-checked in Compose

**When you want this.** The PostgreSQL service of a Compose deployment:
reachable by the backend only, keeping its data across restarts and
upgrades, and able to say when it is ready to take connections.

**The shape.** The `db` service publishes NO port; it joins a user-defined
network that only the web service also joins, and the web service reaches it
by its service name (`Host=db`). Its data directory is a named volume, so
removing the container keeps the data. Its health check runs `pg_isready`
inside the container; Compose reads it for `depends_on`.

**Code.**

```yaml
# Adapted from CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
  db:
    image: postgres:...
    restart: unless-stopped
    environment:
      POSTGRES_USER: worksite
      POSTGRES_PASSWORD: ${WORKSITE_DB_PASSWORD:?set WORKSITE_DB_PASSWORD in .env}
      POSTGRES_DB: postgres
    volumes:
      - worksite-db:/var/lib/postgresql
    # Nothing is published to the host: only the web container, on the private network below,
    # can reach the database.
    networks: [worksite]
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U worksite -d postgres"]
      interval: 3s
      timeout: 3s
      retries: 20
```

```yaml
# From CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
volumes:
  worksite-db:

networks:
  worksite:
```

**Watch for.**
- `POSTGRES_DB: postgres` makes the image create only its maintenance
  database. The application database (`worksite`, named in the web
  service's connection string) is created by the backend itself on first
  start (see "Create the application database from the maintenance
  database" in BLUEPRINTS-PostgreSqlDataAccess.md).
- The data lives in the volume, not in the container: `stop` (compose
  `down`) removes the containers and keeps `worksite-db`, so the next `run`
  finds the same database, users and demo data.
- Compose names the volume after the project: `name: worksite` plus
  `worksite-db` gives `worksite_worksite-db`, the name the MAINTAINER-README
  tells you to remove to start from an empty database.
- A build-program test keeps the promise that the `db` service has no
  `ports:` (see "Guard the application's own rules with ordinary tests" in
  BLUEPRINTS-Testing-BuildProgramAndFrontend.md).

**See also.** "Run the backend and its database with Docker Compose, secrets
from the settings file", for the whole Compose file.

### Start the backend only after PostgreSQL is healthy, and keep both running

**When you want this.** The web container must not start (and fail its
migration) while PostgreSQL is still initialising, and both containers
should come back after a crash or a reboot of the Docker engine.

**The shape.** `depends_on` with `condition: service_healthy` makes Compose
wait for the `db` health check before starting `web`. `restart:
unless-stopped` on both restarts them unless someone stopped them. The build
program's `up` adds `--wait-timeout 120` so Compose gives up rather than
hanging. Inside the backend, the migration and seeding run BEFORE the
pipeline is built, so a container that answers HTTP has a current schema.

**Code.**

```yaml
# From CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
  web:
    image: worksite-web:local
    build:
      context: ../artifacts/publish
      dockerfile: ../../docker/Dockerfile
    restart: unless-stopped
    depends_on:
      db:
        condition: service_healthy
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/ContainerStep.cs
    /// <summary>
    /// Builds the web image and starts both containers in the background.
    /// </summary>
    /// <param name="cancellationToken">Stops docker.</param>
    /// <exception cref="BuilderException">Compose failed.</exception>
    public async Task UpAsync(CancellationToken cancellationToken = default)
    {
        _runner.Say("Building the web image and starting the containers ...");
        var result = await _runner.RunAsync("docker", ComposeArguments("up", "--build", "--detach", "--wait-timeout", "120"), _paths.Layout.Root, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new BuilderException("`docker compose up` failed:" + Environment.NewLine + ToolRunner.Tail(result.Output, 40));
        }
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Program.cs
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddWorkSite();
        var app = builder.Build();

        try
        {
            app.Services.GetRequiredService<WorkSiteSettings>();
        }
        catch (WorkSiteConfigurationException e)
        {
            app.Logger.LogCritical("{Message}", e.Message);
            throw;
        }

        await DatabaseInitializer.InitializeAsync(app.Services, app.Lifetime.ApplicationStopping);
        app.UseWorkSite();
        await app.RunAsync();
```

**Watch for.**
- When the database is not reachable at start, `MigrateAsync` throws, the
  process ends, and `restart: unless-stopped` starts it again: a
  restart loop visible in the web container's logs, not a half-started
  site.
- The web image has no health check of its own; the build program's wait
  on `/api/health` from outside plays that part (see "Wait for the deployed
  site with a probe that trusts exactly one certificate").

### Configure the containerized backend through environment variables

**When you want this.** One image for every environment, with the settings
supplied from outside: the connection string, keys, flags and ASP.NET
Core's own settings, all as environment variables.

**The shape.** ASP.NET Core reads environment variables as configuration,
with `__` (two underscores) as the section separator:
`ConnectionStrings__WorkSite` is `ConnectionStrings:WorkSite`, which
`configuration.GetConnectionString("WorkSite")` returns; `Jwt__SigningKey`
is `Jwt:SigningKey`, bound into the `Jwt` section's class. Compose fills
each value from `.env` with `${NAME}`; `${NAME:?message}` refuses to start
when the value is empty or missing, `${NAME:-default}` supplies a default.
`appsettings.json` in the image holds the non-secret defaults.

**Code.**

```yaml
# From CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_URLS: https://+:8443
      ASPNETCORE_Kestrel__Certificates__Default__Path: /https/worksite-dev.pfx
      ASPNETCORE_Kestrel__Certificates__Default__Password: ${WORKSITE_CERT_PASSWORD:?set WORKSITE_CERT_PASSWORD in .env}
      ConnectionStrings__WorkSite: Host=db;Port=5432;Database=worksite;Username=worksite;Password=${WORKSITE_DB_PASSWORD};SSL Mode=Disable
      Jwt__SigningKey: ${WORKSITE_JWT_SIGNING_KEY:?set WORKSITE_JWT_SIGNING_KEY in .env}
      Demo__Enabled: ${WORKSITE_DEMO_ENABLED:-false}
      Demo__Username: ${WORKSITE_DEMO_USERNAME:-demo}
      Demo__Password: ${WORKSITE_DEMO_PASSWORD:-}
    volumes:
      - ${WORKSITE_CERT_FILE:?set WORKSITE_CERT_FILE in .env}:/https/worksite-dev.pfx:ro
    ports:
      - "127.0.0.1:${WORKSITE_HTTPS_PORT:-8443}:8443"
    networks: [worksite]
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
    /// <summary>The configuration key of the database connection string.</summary>
    public const string ConnectionStringName = "WorkSite";

    /// <summary>The PostgreSQL connection string (<c>ConnectionStrings__WorkSite</c>, required).</summary>
    public string ConnectionString { get; set; }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
    public static WorkSiteSettings Load(IConfiguration configuration)
    {
        var settings = new WorkSiteSettings
        {
            ConnectionString = configuration.GetConnectionString(ConnectionStringName),
        };
        configuration.GetSection("Jwt").Bind(settings.Jwt);
        configuration.GetSection("Auth").Bind(settings.Auth);
        configuration.GetSection("Demo").Bind(settings.Demo);
        configuration.GetSection("Security").Bind(settings.Security);
        configuration.GetSection("RateLimiting").Bind(settings.RateLimiting);
        if (string.IsNullOrWhiteSpace(settings.Security.ContentSecurityPolicy))
        {
            settings.Security.ContentSecurityPolicy = SecuritySettings.DefaultContentSecurityPolicy;
        }

        var problems = settings.Validate();
        if (problems.Count > 0)
        {
            throw new WorkSiteConfigurationException(problems);
        }

        return settings;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            problems.Add("ConnectionStrings__WorkSite is required: the PostgreSQL connection string, " +
                         "for example Host=db;Database=worksite;Username=worksite;Password=...");
        }
```

The values come from the settings file `.env`, made from the committed
`.env.example` (see "Create the settings file with random secrets from a
committed example").

**Watch for.**
- `ConnectionStrings__WorkSite` uses `${WORKSITE_DB_PASSWORD}` without `:?`:
  the `db` service's own `${WORKSITE_DB_PASSWORD:?...}` already refuses an
  empty value for the whole file.
- `SSL Mode=Disable` is in the connection string because the database
  traffic never leaves the private Compose network; a database reached over
  a real network needs `Require` or `VerifyFull` (CodeBrix.PostgresClient
  AGENT-README, CONNECTION STRINGS).
- `ASPNETCORE_ENVIRONMENT: Production` turns on HSTS in the sample's pipeline
  (`UseHsts` runs outside Development).
- The settings class names each value by its environment-variable spelling
  in its messages, so a container that fails to start says exactly which
  variable to set.
- `Demo__Password: ${WORKSITE_DEMO_PASSWORD:-}` may be empty in Compose; the
  backend's own check then fails start-up if `Demo__Enabled` is true.
- `.env` is read by Compose for interpolation only; the web container sees
  only the variables listed under `environment:`.

**See also.** "Fail start-up with one message that lists every configuration
problem" and "Give each configuration section a small class with defaults and
the variable name in its docs" in BLUEPRINTS-BackendDataAndServices.md;
"Create the settings file with random secrets from a committed example".

### Serve HTTPS from the container with a mounted certificate

**When you want this.** The containerized backend should speak HTTPS itself
(the sign-in cookies are `Secure`), with a certificate the image does not
contain.

**The shape.** Kestrel is told where to listen and which certificate to use
entirely through ASP.NET Core's environment variables:
`ASPNETCORE_URLS=https://+:8443`, and the default certificate's path and
password under `ASPNETCORE_Kestrel__Certificates__Default__`. The `.pfx` is
bind-mounted read-only at that path. The host publishes the port on
`127.0.0.1` only. Outside Development the pipeline adds HSTS.

**Code.**

```yaml
# From CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_URLS: https://+:8443
      ASPNETCORE_Kestrel__Certificates__Default__Path: /https/worksite-dev.pfx
      ASPNETCORE_Kestrel__Certificates__Default__Password: ${WORKSITE_CERT_PASSWORD:?set WORKSITE_CERT_PASSWORD in .env}
```

```yaml
# From CodeBrix.WebPlatform/samples/WorkSite/docker/compose.yaml
    volumes:
      - ${WORKSITE_CERT_FILE:?set WORKSITE_CERT_FILE in .env}:/https/worksite-dev.pfx:ro
    ports:
      - "127.0.0.1:${WORKSITE_HTTPS_PORT:-8443}:8443"
```

The certificate file is written by the build program (see "Export the HTTPS
development certificate for a container"), world-readable because the
container's user is not the developer:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/DevCertificateStep.cs
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // The web container runs as an unprivileged user that is not this user, so the file
            // must be world-readable to be usable through the bind mount. The private key inside
            // is encrypted with the password.
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }
```

**Watch for.**
- The container always listens on 8443; the host side is
  `WORKSITE_HTTPS_PORT` (default 8443), which is also the port `run` probes
  and prints.
- `127.0.0.1:` on the published port keeps the site off the machine's
  network interfaces; a build-program test checks the prefix is there.
- The development certificate is for `localhost`. For a real host name you
  would mount a certificate for that name the same way; the sample shows
  only the development certificate.
- `run` refuses an expired certificate and prints the three commands that
  renew it; the export never changes what the machine trusts.

**See also.** "Configure the containerized backend through environment
variables"; "Wait for the deployed site with a probe that trusts exactly one
certificate".

### Run Redis beside the backend in Docker Compose

**When you want this.** The deployed backend gets its cache: a Redis container
on the same private network as the web container, started before it, never
published to the host.

**The shape.** A `cache` service beside `db` and `web`: the Redis image, no
persistence (`--save ""`, `--appendonly no`), a memory cap with
least-recently-used eviction, a `redis-cli ping` health check. The web service
gets `ConnectionStrings__Redis: cache:6379` and waits for the cache to be
healthy. The expiry comes from `.env` with a default.

**Code.**

```yaml
# Pattern
  cache:
    image: redis:alpine
    restart: unless-stopped
    # A pure cache: nothing is written to disk, and when memory runs short the least recently
    # used keys go first. Losing it costs speed, never data.
    command: ["redis-server", "--save", "", "--appendonly", "no", "--maxmemory", "128mb", "--maxmemory-policy", "allkeys-lru"]
    # Nothing is published to the host: only the web container can reach it.
    networks: [worksite]
    healthcheck:
      test: ["CMD", "redis-cli", "ping"]
      interval: 3s
      timeout: 3s
      retries: 20
```

```yaml
# Pattern
    depends_on:
      db:
        condition: service_healthy
      cache:
        condition: service_healthy
```

```yaml
# Pattern
      ConnectionStrings__Redis: cache:6379
      Cache__ReportMinutes: ${WORKSITE_REPORT_CACHE_MINUTES:-10}
```

```shell
# Pattern
# How long a cached report lives, in minutes. Every change to a user's data clears that user's
# cached reports at once; this is only the upper bound.
WORKSITE_REPORT_CACHE_MINUTES=10
```

**Watch for.**
- No volume: a cache that survives a restart can serve data from before a
  change it never heard about. Start empty.
- The Redis image has no health check of its own; the compose file supplies
  it. `CMD` form needs no shell.
- With `depends_on ... service_healthy` the web container waits; the backend's
  `AbortOnConnectFail = false` covers a cache that restarts later.
- A new container image goes into the application's own
  `THIRD-PARTY-NOTICES.txt` (under "Container images") with its licence (see
  "Write the application's own notices file by hand" in
  BLUEPRINTS-DeploymentAndSize.md).

**See also.** "Keep the database private, durable and health-checked in
Compose", the service this one mirrors; BLUEPRINTS-RedisCaching.md, for the
backend side of the cache.

## Running and maintaining the deployment

### Wait for the deployed site with a probe that trusts exactly one certificate

**When you want this.** After `compose up` returns, the backend may still be
migrating. You want "the site works" - over HTTPS, through the real
pipeline, with the database answering - without switching certificate
validation off.

**The shape.** The backend's `/api/health` reads the schema version from the
database (so it fails while the database is unreachable). The build program
polls it once a second until a deadline, with an `HttpClient` whose TLS
callback accepts only a server certificate whose SHA-256 hash equals the
exported certificate's thumbprint. On timeout, the error carries the web
container's last log lines.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/ContainerStep.cs
    /// <summary>
    /// Waits until <c>https://localhost:&lt;port&gt;/api/health</c> answers 200. The connection
    /// is accepted only when the server presents exactly the exported development certificate
    /// (compared by SHA-256 thumbprint), so the wait does not depend on what this machine's
    /// certificate stores trust.
    /// </summary>
    /// <param name="port">The HTTPS port.</param>
    /// <param name="certificateThumbprint">The expected certificate's SHA-256 thumbprint (hex).</param>
    /// <param name="timeout">How long to keep trying.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>True when the site answered in time.</returns>
    public static async Task<bool> WaitUntilHealthyAsync(int port, string certificateThumbprint, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var handler = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                    certificate != null && string.Equals(
                        Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData())),
                        certificateThumbprint,
                        StringComparison.OrdinalIgnoreCase),
            },
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var response = await client.GetAsync($"https://localhost:{port}/api/health", cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return true;
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                // Not up yet.
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
        }

        return false;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/HealthController.cs
    /// <summary>Reports whether the database answers, and its schema version.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 <c>{ status: "ok", databaseVersion }</c>; 503 when the database does not answer.</returns>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        try
        {
            var version = await _schemaVersion.GetCurrentVersionAsync(cancellationToken);
            return Ok(new HealthResponse { Status = "ok", DatabaseVersion = version });
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogError(e, "The health check could not reach the database.");
            return StatusCode(503, new HealthResponse { Status = "unavailable", DatabaseVersion = 0 });
        }
    }
```

**Watch for.**
- Connection refusals and timeouts while the container starts are expected
  and swallowed; a cancellation by the user is not (the `when` filter
  checks the token).
- 503 from the health action is "running but the database does not
  answer"; it is retried like any other non-success answer.
- The health action is `[WireIgnore]` and `[AllowAnonymous]`: no generated
  client, no sign-in. The build program's tests check that the client
  generator does not see a "Health" controller.
- Pinning the certificate by thumbprint is safer than switching validation
  off: only the server holding that exact certificate is accepted, and the
  wait works whether or not the machine trusts the certificate.

**See also.** "Leave a health probe out of the generated client with
[WireIgnore]" in BLUEPRINTS-BackendContractAndClient.md; "Report the schema
version from the health probe" in BLUEPRINTS-PostgreSqlDataAccess.md.

### Read the web container's logs when something goes wrong

**When you want this.** The backend logs to the console; in a container
that is `docker compose logs`. A deployment tool should show those lines
itself when the site does not come up.

**The shape.** `WebLogsAsync` runs `compose logs --no-color --tail N web`
with the sample's Compose and settings files; `RunAsync` appends the last
40 lines to its error. The backend's start-up writes what it did with the
database (created, migrated, seeded) at Information level under its own
categories, and the PostgreSQL client's own categories (`PgSql.*`) are
raised to Warning in `appsettings.json`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/ContainerStep.cs
    /// <summary>
    /// Returns the last lines the web container logged.
    /// </summary>
    /// <param name="lines">How many lines.</param>
    /// <param name="cancellationToken">Stops docker.</param>
    public async Task<string> WebLogsAsync(int lines = 40, CancellationToken cancellationToken = default)
    {
        var result = await _runner.RunAsync("docker", ComposeArguments("logs", "--no-color", "--tail", lines.ToString(System.Globalization.CultureInfo.InvariantCulture), "web"), _paths.Layout.Root, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.Output;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/DatabaseInitializer.cs
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var settings = services.GetRequiredService<WorkSiteSettings>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("WorkSite.Startup");

        var migrator = new DatabaseMigrator(settings.ConnectionString,
            services.GetRequiredService<ILoggerFactory>().CreateLogger<DatabaseMigrator>());
        var migration = await migrator.MigrateAsync(cancellationToken);
        if (migration.DatabaseCreated)
        {
            logger.LogInformation("Created database {Database}.", migrator.DatabaseName);
        }

        logger.LogInformation(
            migration.AppliedScripts.Count == 0
                ? "Database schema already current at version {Version} ({Applied} scripts applied)."
                : "Database schema now at version {Version} ({Applied} scripts applied).",
            migration.CurrentVersion, migration.AppliedScripts.Count);
```

From `CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "PgSql": "Warning"
    }
  },
```

**Watch for.**
- Always pass `--file` and `--env-file` (here through `ComposeArguments`), so
  `docker compose logs` reads this application's project and not one found
  in the current folder.
- A configuration problem is logged as one Critical line listing every
  problem before the process ends (Program.cs), so the log tail shows it.

### Upgrade a running deployment, schema included

**When you want this.** You changed the backend, the frontend or the schema
and want the running site to have the change without losing its data.

**The shape.** Run `run` again. It rebuilds the frontend, publishes into an
emptied folder (see "Package the published backend, with its built frontend,
as a container image"), and `compose up --build` rebuilds `worksite-web:local` and
recreates the web container from it; the `db` container and its volume are
left as they are. The new backend's start-up applies only the schema scripts
newer than the version recorded in `schema_version`, each in its own
transaction, under the advisory lock. `stop` removes the containers and
keeps the volume; nothing in the sample deletes the volume.

**Code.**

`stop` is Compose's `down`, which keeps the volume:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/build/WorkSite.BuildFrontend/Steps/ContainerStep.cs
    /// <summary>
    /// Stops and removes both containers and their network. The database volume is kept, so
    /// the data is there again on the next start.
    /// </summary>
    /// <param name="cancellationToken">Stops docker.</param>
    /// <exception cref="BuilderException">Compose failed.</exception>
    public async Task DownAsync(CancellationToken cancellationToken = default)
    {
        var result = await _runner.RunAsync("docker", ComposeArguments("down"), _paths.Layout.Root, echo: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new BuilderException("`docker compose down` failed:" + Environment.NewLine + ToolRunner.Tail(result.Output, 20));
        }
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Schema/DatabaseMigrator.cs
            var previous = await ReadVersionAsync(connection, cancellationToken);
            var applied = new List<MigrationScript>();
            foreach (var script in _scripts.Where(s => s.Version > previous))
            {
                await ApplyAsync(connection, script, cancellationToken);
                applied.Add(script);
            }
```

**Watch for.**
- Schema scripts only ever ADD (the migrator's remarks): a new column with a
  default, a new table, a new index. An upgrade that needs data moved is
  written as such a script too; editing an applied script changes nothing on
  databases that already recorded it.
- A failing script is rolled back and stops start-up with
  `MigrationFailedException`; the web container then restarts in a loop and
  the old schema is untouched. Fix the script and run again.
- `stop` needs `.env` (Compose reads it for `${...}` even when stopping).
- The `db` image is pinned to one PostgreSQL major version (a test refuses
  `postgres:latest`), so `run` never moves the database server under the
  data. The sample has no step for moving the data to another major
  version.

**See also.** "Version the database schema with embedded SQL scripts applied
at start-up" in BLUEPRINTS-PostgreSqlDataAccess.md.

### Run the backend and the database without the containers

**When you want this.** Day-to-day backend work: build and test without
building an image, or start the backend from a folder to check it in a
browser.

**The shape.** The sample offers three things that need no Compose
deployment. (1) `dotnet build WorkSite.slnx` and `dotnet test --solution
WorkSite.slnx` build and test the whole backend; the tests start their own
throw-away PostgreSQL container through the CodeBrix.Docker library (Docker
must be running, but no `.env`, no image, no Compose). (2) A backend started
from a publish folder (`artifacts/publish`, as `run` leaves it) serves the
API and the built frontend; it needs only what the settings check lists:
the connection string of any reachable PostgreSQL server and a signing key,
as environment variables or configuration. It creates its own database on
that server on first start. (3) `serve` runs `dx serve` with hot reload for
the frontend alone.

**Code.**

```text
# From CodeBrix.WebPlatform/samples/WorkSite/MAINTAINER-README.txt
The backend alone builds and tests with plain dotnet:

    dotnet build WorkSite.slnx
    dotnet test --solution WorkSite.slnx

The backend tests start a throw-away PostgreSQL container through
CodeBrix.Docker and fail (they do not skip) when Docker is not available.
```

What a backend started anywhere must be given (the start-up check names the
environment variables):

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            problems.Add("ConnectionStrings__WorkSite is required: the PostgreSQL connection string, " +
                         "for example Host=db;Database=worksite;Username=worksite;Password=...");
        }

        if (string.IsNullOrWhiteSpace(Jwt.SigningKey))
        {
            problems.Add("Jwt__SigningKey is required: a random secret of at least 32 bytes used to sign access tokens.");
        }
        else if (Encoding.UTF8.GetByteCount(Jwt.SigningKey) < 32)
        {
            problems.Add("Jwt__SigningKey must be at least 32 bytes long.");
        }
```

**Watch for.**
- The backend project has no `Properties/launchSettings.json` and its
  `appsettings.json` holds no connection string, so `dotnet run` in the
  project folder stops at once with the configuration message until
  `ConnectionStrings__WorkSite` and `Jwt__SigningKey` are set. That is
  deliberate (NO SECRETS IN THE REPOSITORY).
- Start a backend from its PUBLISH folder (or with that folder as the
  working directory): its content root is where it looks for
  `frontend-built/` (see "Package the published backend, with its built
  frontend, as a container image").
- The `db` container publishes no port, so a backend outside Compose cannot
  use the Compose database; point it at another PostgreSQL server.
- `serve` gives you the frontend only. Its REST calls and hubs need a backend
  at the same origin, and WorkSite's `Dioxus.toml` sets no proxy for `/api`,
  so under `serve` they fail (see "Pass /api from the dx development server to the
  backend" in BLUEPRINTS-ProjectLayoutAndBuild.md for the table that adds
  one).
