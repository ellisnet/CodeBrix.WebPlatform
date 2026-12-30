// ===============================================================================================
// NOTICE OF CHANGE (Apache License, Version 2.0, section 4(b)): this file is ADDED to the
// crates.io release of dioxus-web 0.7.10 by the CodeBrix.WebPlatform project; the release does
// not have it.
// Every change to the crate, with its reason, is recorded in the CodeBrix.WebPlatform repository
// (https://github.com/ellisnet/CodeBrix.WebPlatform), in
// src/CodeBrix.WebPlatform.FrontendBuilder/Rust/vendoring/dioxus-web.
// ===============================================================================================
// CodeBrix change: this file is new: which node an ordinary draw would have left each number with.

//! What Dioxus writes to the page while every change is skipped, carried out on nodes that have no
//! content: only what they are, their number, and where they stand.
//!
//! It answers one question. Dioxus's core can give one number to two nodes of a page (it gives the
//! numbers of nodes behind a suspense fallback back twice). An ordinary draw goes on all the same:
//! the interpreter's table holds, for each number, the node that got it last, and later changes
//! reach that one. The HTML of a page and the application's tree do not say which that is; the
//! order of the calls does. Everything here follows the interpreter (`src/ts/core.ts` and
//! `src/unified_bindings.rs` of dioxus-interpreter-js) call by call.

use dioxus_core::TemplateNode;
use rustc_hash::{FxHashMap, FxHashSet};

/// What a node is.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Kind {
    /// An element.
    Element,
    /// A text.
    Text,
    /// The comment that marks an empty place.
    Placeholder,
}

#[derive(Debug)]
struct Node {
    kind: Kind,
    /// The number the node was given; none for a node of a template that never changes.
    number: Option<u32>,
    parent: Option<usize>,
    children: Vec<usize>,
}

/// A number that more than one place of the page has.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Shared {
    /// The number.
    pub number: u32,
    /// The place that keeps it: later changes to the number reach its node.
    pub keeps: usize,
    /// The other places that have it.
    pub others: Vec<usize>,
}

/// The page as an ordinary draw would have made it.
#[derive(Debug)]
pub struct Drawn {
    /// Every node there has ever been, the oldest first; the first is the root element.
    nodes: Vec<Node>,
    /// The interpreter's table: the node that was given a number last.
    table: FxHashMap<u32, usize>,
    /// The interpreter's stack.
    stack: Vec<usize>,
}

impl Default for Drawn {
    fn default() -> Self {
        let mut drawn = Drawn {
            nodes: Vec::new(),
            table: FxHashMap::default(),
            stack: Vec::new(),
        };
        let root = drawn.add(Kind::Element);
        drawn.table.insert(0, root);
        drawn
    }
}

impl Drawn {
    fn add(&mut self, kind: Kind) -> usize {
        self.nodes.push(Node {
            kind,
            number: None,
            parent: None,
            children: Vec::new(),
        });
        self.nodes.len() - 1
    }

    fn give(&mut self, node: usize, number: u32) {
        self.nodes[node].number = Some(number);
        self.table.insert(number, node);
    }

    fn create(&mut self, kind: Kind, number: u32) {
        let node = self.add(kind);
        self.give(node, number);
        self.stack.push(node);
    }

    /// The node of a template, with everything in it.
    fn clone_of(&mut self, template: &TemplateNode) -> usize {
        match template {
            TemplateNode::Element { children, .. } => {
                let node = self.add(Kind::Element);
                for child in *children {
                    let child = self.clone_of(child);
                    self.nodes[child].parent = Some(node);
                    self.nodes[node].children.push(child);
                }
                node
            }
            TemplateNode::Text { .. } => self.add(Kind::Text),
            TemplateNode::Dynamic { .. } => self.add(Kind::Placeholder),
        }
    }

    /// The last `many` nodes of the stack, taken off it.
    fn pop(&mut self, many: usize) -> Vec<usize> {
        self.stack.split_off(self.stack.len().saturating_sub(many))
    }

    /// The node at `path` under the last node of the stack.
    fn child(&self, path: &[u8]) -> Option<usize> {
        path.iter().try_fold(*self.stack.last()?, |node, index| {
            self.nodes[node].children.get(*index as usize).copied()
        })
    }

    /// Takes a node away from where it stands, and says where that was.
    fn detach(&mut self, node: usize) -> Option<(usize, usize)> {
        let parent = self.nodes[node].parent.take()?;
        let siblings = &mut self.nodes[parent].children;
        let index = siblings.iter().position(|sibling| *sibling == node)?;
        siblings.remove(index);
        Some((parent, index))
    }

    fn append(&mut self, parent: usize, nodes: Vec<usize>) {
        for node in nodes {
            self.detach(node);
            self.nodes[node].parent = Some(parent);
            self.nodes[parent].children.push(node);
        }
    }

    /// Puts nodes before or behind another. As in a browser nothing happens beside a node that
    /// stands nowhere.
    fn insert(&mut self, beside: usize, behind: bool, nodes: Vec<usize>) {
        let Some(parent) = self.nodes[beside].parent else {
            return;
        };
        for node in &nodes {
            if *node != beside {
                self.detach(*node);
            }
        }
        let siblings = &self.nodes[parent].children;
        let at = siblings.iter().position(|sibling| *sibling == beside);
        let mut at = at.unwrap_or(siblings.len()) + usize::from(behind);
        for node in nodes.into_iter().filter(|node| *node != beside) {
            self.nodes[node].parent = Some(parent);
            self.nodes[parent].children.insert(at, node);
            at += 1;
        }
    }

    /// `WriteMutations::append_children`
    pub fn append_children(&mut self, number: u32, many: usize) {
        let nodes = self.pop(many);
        if let Some(parent) = self.table.get(&number) {
            self.append(*parent, nodes);
        }
    }

    /// `WriteMutations::assign_node_id`
    pub fn assign_node_id(&mut self, path: &[u8], number: u32) {
        if let Some(node) = self.child(path) {
            self.give(node, number);
        }
    }

    /// `WriteMutations::create_placeholder`
    pub fn create_placeholder(&mut self, number: u32) {
        self.create(Kind::Placeholder, number);
    }

    /// `WriteMutations::create_text_node`
    pub fn create_text_node(&mut self, number: u32) {
        self.create(Kind::Text, number);
    }

    /// `WriteMutations::load_template`, with the first node of the template that is loaded.
    pub fn load_template(&mut self, root: &TemplateNode, number: u32) {
        let node = self.clone_of(root);
        self.give(node, number);
        self.stack.push(node);
    }

    /// `WriteMutations::replace_node_with`
    pub fn replace_node_with(&mut self, number: u32, many: usize) {
        let nodes = self.pop(many);
        if let Some(node) = self.table.get(&number).copied() {
            self.replace(node, nodes);
        }
    }

    /// `WriteMutations::replace_placeholder_with_nodes`
    pub fn replace_placeholder_with_nodes(&mut self, path: &[u8], many: usize) {
        let nodes = self.pop(many);
        if let Some(node) = self.child(path) {
            self.replace(node, nodes);
        }
    }

    fn replace(&mut self, node: usize, nodes: Vec<usize>) {
        let stays = nodes.contains(&node);
        self.insert(node, true, nodes);
        if !stays {
            self.detach(node);
        }
    }

    /// `WriteMutations::insert_nodes_after`
    pub fn insert_nodes_after(&mut self, number: u32, many: usize) {
        let nodes = self.pop(many);
        if let Some(node) = self.table.get(&number).copied() {
            self.insert(node, true, nodes);
        }
    }

    /// `WriteMutations::insert_nodes_before`
    pub fn insert_nodes_before(&mut self, number: u32, many: usize) {
        let nodes = self.pop(many);
        if let Some(node) = self.table.get(&number).copied() {
            self.insert(node, false, nodes);
        }
    }

    /// `WriteMutations::remove_node`. The table keeps the node, as the interpreter's does.
    pub fn remove_node(&mut self, number: u32) {
        if let Some(node) = self.table.get(&number).copied() {
            self.detach(node);
        }
    }

    /// `WriteMutations::push_root`
    pub fn push_root(&mut self, number: u32) {
        if let Some(node) = self.table.get(&number).copied() {
            self.stack.push(node);
        }
    }

    /// The numbers that more than one of `places` has, and which place of each keeps it. The places
    /// are those of the application's page in the order of the document, each with its number.
    pub fn shared(&self, places: &[(u32, Kind)]) -> Vec<Shared> {
        let mut holders: FxHashMap<u32, Vec<usize>> = FxHashMap::default();
        for (place, (number, _)) in places.iter().enumerate() {
            holders.entry(*number).or_default().push(place);
        }
        holders.retain(|_, places| places.len() > 1);
        if holders.is_empty() {
            return Vec::new();
        }

        let mut nodes: FxHashMap<u32, Vec<usize>> = FxHashMap::default();
        self.in_order(0, &mut |number, node| {
            if holders.contains_key(&number) {
                nodes.entry(number).or_default().push(node);
            }
        });
        let mut shared = Vec::new();
        for (number, mut holders) in holders {
            let nodes = nodes.remove(&number).unwrap_or_default();
            let last = self.table.get(&number).copied();
            let kind = |place: &usize| places[*place].1;
            let kinds = nodes.iter().map(|node| self.nodes[*node].kind);
            let keeps = if kinds.eq(holders.iter().map(kind)) {
                // The places are these nodes, in this order. The node that has the number is one of
                // them, or gone since: then the youngest has it.
                let node = nodes.iter().position(|node| Some(*node) == last);
                node.or_else(|| (0..nodes.len()).max_by_key(|index| nodes[*index]))
            } else {
                // Changes that reached the wrong node have made an ordinary draw another page than
                // the application's own. What the node is tells the most then.
                let wanted = last.map(|node| self.nodes[node].kind);
                holders.iter().rposition(|place| Some(kind(place)) == wanted)
            };
            let keeps = holders.remove(keeps.unwrap_or(holders.len() - 1));
            shared.push(Shared {
                number,
                keeps,
                others: holders,
            });
        }
        shared
    }

    /// The numbers the table holds that none of `places` has, each with what its node is. The nodes
    /// are not on the page; Dioxus's core goes on changing some of them while they are behind a
    /// fallback, and in an ordinary draw the table still has them.
    pub fn gone(&self, places: &[(u32, Kind)]) -> Vec<(u32, Kind)> {
        let on_page: FxHashSet<u32> = places.iter().map(|(number, _)| *number).collect();
        let table = self.table.iter().filter(|(number, _)| **number != 0);
        let gone = table.filter(|(number, _)| !on_page.contains(number));
        gone.map(|(number, node)| (*number, self.nodes[*node].kind))
            .collect()
    }

    /// Every numbered node under `node`, in the order of the document.
    fn in_order(&self, node: usize, each: &mut impl FnMut(u32, usize)) {
        for child in &self.nodes[node].children {
            if let Some(number) = self.nodes[*child].number {
                each(number, *child);
            }
            self.in_order(*child, each);
        }
    }
}
