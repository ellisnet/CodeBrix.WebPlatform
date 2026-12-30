//! The order in which the router tries an enum's endpoints, so that "the first route of the table
//! that matches an address" is the page the router shows for it.
//!
//! The router's derive (`ParseRouteTree` in `dioxus-router-macro`) sorts the endpoints into a tree
//! and writes code that walks it: at each place it tries the fixed segments first, then the
//! nests, dynamic segments and endpoints in the order in which they stand in the enum, then the
//! endpoints that end in a catch-all; the first one that takes the whole address is the answer,
//! and one that does not is stepped over. Whether an endpoint takes an address depends on its own
//! segments alone, so the walk is the same as trying the endpoints one after the other in the
//! order in which it reaches them. This builds the same tree in the same way (what is merged and
//! what is not decides the order, so it is followed to the letter) and reads that order off it.

use crate::route_enum::{Endpoint, RouteEnum};
use crate::segments::Segment;

/// A place in the router's tree.
enum Node {
    /// A fixed segment and what follows it.
    Fixed { text: String, children: Vec<usize> },
    /// A nest and what is in it. The router makes one for each endpoint in the nest.
    Nest { children: Vec<usize> },
    /// An endpoint (an index into the enum's endpoints).
    End { endpoint: usize, ends_in_catch_all: bool },
}

#[derive(Default)]
struct Tree {
    nodes: Vec<Node>,
}

/// The endpoints' indexes in the order in which the router tries them.
pub(crate) fn of(routes: &RouteEnum) -> Vec<usize> {
    let mut tree = Tree::default();
    let mut roots = Vec::new();
    for (index, endpoint) in routes.endpoints.iter().enumerate() {
        tree.add(routes, index, endpoint, &mut roots);
    }

    let mut order = Vec::new();
    tree.walk(&roots, &mut order);
    order
}

impl Tree {
    fn insert(&mut self, node: Node) -> usize {
        self.nodes.push(node);
        self.nodes.len() - 1
    }

    /// The list of nodes below a node, or the roots.
    fn list<'a>(&'a mut self, at: Option<usize>, roots: &'a mut Vec<usize>) -> &'a mut Vec<usize> {
        match at.map(|id| &mut self.nodes[id]) {
            Some(Node::Fixed { children, .. } | Node::Nest { children }) => children,
            Some(Node::End { .. }) | None => roots,
        }
    }

    /// The fixed segment of this text directly below a node, when there is one.
    fn find(&mut self, at: Option<usize>, roots: &mut Vec<usize>, wanted: &str) -> Option<usize> {
        let list = self.list(at, roots).clone();
        list.into_iter().find(|&id| matches!(&self.nodes[id], Node::Fixed { text, .. } if text == wanted))
    }

    fn add(&mut self, routes: &RouteEnum, index: usize, endpoint: &Endpoint, roots: &mut Vec<usize>) {
        let mut at = None;
        for &nest in &endpoint.nests {
            // The fixed segments a nest starts with are shared; the rest of it is not.
            for segment in &routes.nests[nest] {
                let Segment::Fixed(text) = segment else { break };
                at = Some(match self.find(at, roots, text) {
                    Some(found) => found,
                    None => {
                        let node = self.insert(Node::Fixed { text: text.clone(), children: Vec::new() });
                        self.list(at, roots).push(node);
                        node
                    }
                });
            }

            let node = self.insert(Node::Nest { children: Vec::new() });
            self.list(at, roots).push(node);
            at = Some(node);
        }

        // Of the endpoint's own fixed segments only the FIRST is shared with what is there; below
        // it the router starts a branch of its own.
        let fixed = leading_fixed(&endpoint.segments);
        let mut below = self.insert(Node::End { endpoint: index, ends_in_catch_all: matches!(endpoint.segments.last(), Some(Segment::CatchAll(_))) });
        for text in fixed.iter().skip(1).rev() {
            below = self.insert(Node::Fixed { text: text.clone(), children: vec![below] });
        }

        match fixed.first() {
            Some(text) => match self.find(at, roots, text) {
                Some(found) => self.list(Some(found), roots).push(below),
                None => {
                    let node = self.insert(Node::Fixed { text: text.clone(), children: vec![below] });
                    self.list(at, roots).push(node);
                }
            },
            None => self.list(at, roots).push(below),
        }
    }

    fn walk(&self, list: &[usize], order: &mut Vec<usize>) {
        let mut sorted = list.to_vec();
        sorted.sort_by_key(|&id| match &self.nodes[id] {
            Node::Fixed { .. } => 0,
            Node::Nest { .. } | Node::End { ends_in_catch_all: false, .. } => 1,
            Node::End { ends_in_catch_all: true, .. } => 2,
        });
        for id in sorted {
            match &self.nodes[id] {
                Node::Fixed { children, .. } | Node::Nest { children } => self.walk(children, order),
                Node::End { endpoint, .. } => order.push(*endpoint),
            }
        }
    }
}

/// The fixed segments an endpoint starts with, without an empty one at the end (the `/` of
/// `/page/`, which the router leaves out; the single empty segment of `/` stays).
fn leading_fixed(segments: &[Segment]) -> Vec<String> {
    let last = segments.len().saturating_sub(1);
    segments
        .iter()
        .enumerate()
        .take_while(|(index, segment)| match segment {
            Segment::Fixed(text) => !(text.is_empty() && *index == last && segments.len() > 1),
            _ => false,
        })
        .map(|(_, segment)| match segment {
            Segment::Fixed(text) => text.clone(),
            _ => String::new(),
        })
        .collect()
}
