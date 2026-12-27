using System;
using System.Collections.Generic;

namespace CampusBazaar.DSA.DataStructures
{
    public class TrieNode
    {
        public Dictionary<char, TrieNode> Children { get; set; } = new();
        public List<int> ResourceIds { get; set; } = new();
        public bool IsEndOfWord { get; set; }
    }

    public class Trie
    {
        private readonly object _syncLock = new();
        private TrieNode _root;

        public Trie()
        {
            _root = new TrieNode();
        }

        // Inserts a single word/token and associates it with a ResourceItem ID
        public void InsertWord(string word, int resourceId)
        {
            if (string.IsNullOrWhiteSpace(word))
                return;

            lock (_syncLock)
            {
                _root ??= new TrieNode();
                string normalized = word.ToLowerInvariant().Trim();
                TrieNode current = _root;

                foreach (char ch in normalized)
                {
                    current.Children ??= new Dictionary<char, TrieNode>();
                    current.ResourceIds ??= new List<int>();

                    if (!current.Children.ContainsKey(ch))
                    {
                        current.Children[ch] = new TrieNode();
                    }

                    current = current.Children[ch];
                    current.ResourceIds ??= new List<int>();

                    if (!current.ResourceIds.Contains(resourceId))
                    {
                        current.ResourceIds.Add(resourceId);
                    }
                }

                current.IsEndOfWord = true;
            }
        }

        // Splits a title/phrase into searchable words and inserts each one
        public void InsertPhrase(string phrase, int resourceId)
        {
            if (string.IsNullOrWhiteSpace(phrase))
                return;

            string[] tokens = phrase.Split(
                new[] { ' ', '-', '_', '/', '\\', '.', ',', ':', ';', '(', ')', '[', ']' },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (string token in tokens)
            {
                InsertWord(token, resourceId);
            }
        }

        // Indexes a full resource title into the Trie
        public void IndexTitle(string title, int resourceId)
        {
            InsertPhrase(title, resourceId);
        }

        // Removes a resource ID across all Trie nodes and prunes dead branches
        public void RemoveResourceId(int resourceId)
        {
            lock (_syncLock)
            {
                if (_root == null)
                    return;

                RemoveResourceIdRecursive(_root, resourceId);
            }
        }

        private static bool RemoveResourceIdRecursive(TrieNode node, int resourceId)
        {
            node.ResourceIds?.RemoveAll(id => id == resourceId);

            if (node.Children != null && node.Children.Count > 0)
            {
                var emptyKeys = new List<char>();
                foreach (var kvp in node.Children)
                {
                    if (kvp.Value == null || RemoveResourceIdRecursive(kvp.Value, resourceId))
                    {
                        emptyKeys.Add(kvp.Key);
                    }
                }

                foreach (var key in emptyKeys)
                {
                    node.Children.Remove(key);
                }
            }

            return (node.ResourceIds == null || node.ResourceIds.Count == 0) &&
                   (node.Children == null || node.Children.Count == 0);
        }

        // Returns matching resource IDs for a given prefix
        public List<int> SearchPrefix(string prefix)
        {
            if (string.IsNullOrWhiteSpace(prefix))
                return new List<int>();

            lock (_syncLock)
            {
                if (_root == null)
                    return new List<int>();

                string normalized = prefix.ToLowerInvariant().Trim();
                TrieNode current = _root;

                foreach (char ch in normalized)
                {
                    if (current.Children == null || !current.Children.TryGetValue(ch, out TrieNode? nextNode) || nextNode == null)
                        return new List<int>();

                    current = nextNode;
                }

                return current.ResourceIds != null
                    ? new List<int>(current.ResourceIds)
                    : new List<int>();
            }
        }
    }
}
