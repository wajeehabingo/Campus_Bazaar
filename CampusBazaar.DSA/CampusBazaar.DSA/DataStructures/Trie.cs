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
            if (string.IsNullOrWhiteSpace(word))
                return false;

            string normalized = word.ToLowerInvariant().Trim();
            TrieNode current = _root;

            foreach (char ch in normalized)
            {
                if (!current.Children.TryGetValue(ch, out TrieNode? nextNode))
                {
                    return false;
                }
                current = nextNode;
            }

            return current.IsEndOfWord;
        }

        // Returns matching resource IDs for a given prefix
        public List<int> SearchPrefix(string prefix)
        {
            if (string.IsNullOrWhiteSpace(prefix) || _root == null)
                return new List<int>();

            string normalized = prefix.ToLowerInvariant().Trim();
            TrieNode current = _root;

            foreach (char ch in normalized)
            {
                if (current.Children == null || !current.Children.ContainsKey(ch))
                    return new List<int>();

                current = current.Children[ch];
                if (!current.Children.TryGetValue(ch, out TrieNode? nextNode))
                {
                    return results;
                }
                current = nextNode;
            }

            return current.ResourceIds != null
                ? new List<int>(current.ResourceIds)
                : new List<int>();
        }
    }
}
