using System;
using System.Collections.Generic;
using CampusBazaar.DSA.Algorithms;
using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Models;

namespace CampusBazaar.DSA.Services
{
    public class ResourceDiscoveryService
    {
        private readonly ResourceRepository _repository;
        private readonly Trie _titleTrie;
        private readonly object _syncLock = new();

        public ResourceDiscoveryService(ResourceRepository repository, Trie titleTrie)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _titleTrie = titleTrie ?? throw new ArgumentNullException(nameof(titleTrie));
        }

        // Adds to O(1) hash repository and indexes title in the Trie only if added
        public void AddResource(ResourceItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            lock (_syncLock)
            {
                if (_repository.AddResource(item))
                {
                    _titleTrie.IndexTitle(item.Title, item.Id);
                }
            }
        }

        // Removes from O(1) hash repository and prunes from Trie
        public bool RemoveResource(int id)
        {
            lock (_syncLock)
            {
                _titleTrie.RemoveResourceId(id);
                return _repository.RemoveResource(id);
            }
        }

        // O(1) lookup by ID
        public ResourceItem? GetById(int id)
        {
            lock (_syncLock)
            {
                return _repository.GetResourceById(id);
            }
        }

        // Prefix search via Trie + O(1) fetch from Repository
        public List<ResourceItem> SearchByTitlePrefix(string prefix)
        {
            var matches = new List<ResourceItem>();
            if (string.IsNullOrWhiteSpace(prefix))
            {
                return matches;
            }

            lock (_syncLock)
            {
                List<int> matchedIds = _titleTrie.SearchPrefix(prefix);
                foreach (int id in matchedIds)
                {
                    ResourceItem? item = _repository.GetResourceById(id);
                    if (item != null)
                    {
                        matches.Add(item);
                    }
                }
            }

            return matches;
        }

        // Top-K most downloaded items using a Min-Heap of size K: O(n log K) time, O(K) space
        public List<ResourceItem> GetTopDownloaded(IEnumerable<ResourceItem> items, int topK)
        {
            ArgumentNullException.ThrowIfNull(items);
            if (topK <= 0)
            {
                return new List<ResourceItem>();
            }

            var minHeap = new PriorityQueue<ResourceItem, int>();

            foreach (var item in items)
            {
                if (item == null)
                {
                    continue;
                }

                minHeap.Enqueue(item, item.DownloadCount);

                if (minHeap.Count > topK)
                {
                    minHeap.Dequeue();
                }
            }

            var topItems = new List<ResourceItem>(minHeap.Count);
            while (minHeap.Count > 0)
            {
                topItems.Add(minHeap.Dequeue());
            }

            topItems.Reverse();
            return topItems;
        }

        // Combine filtering (CourseCode / FileType) + Merge Sort by downloads
        public List<ResourceItem> FilterAndSortByDownloads(
            IEnumerable<ResourceItem> items,
            string? courseCode = null,
            string? fileType = null)
        {
            ArgumentNullException.ThrowIfNull(items);

            var filtered = new List<ResourceItem>();
            foreach (var item in items)
            {
                if (item != null)
                {
                    filtered.Add(item);
                }
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                filtered = ResourceSorter.FilterByCourseCode(filtered, courseCode);
            }

            if (!string.IsNullOrWhiteSpace(fileType))
            {
                filtered = ResourceSorter.FilterByFileType(filtered, fileType);
            }

            return ResourceSorter.SortByDownloadsDescending(filtered);
        }
    }
}
