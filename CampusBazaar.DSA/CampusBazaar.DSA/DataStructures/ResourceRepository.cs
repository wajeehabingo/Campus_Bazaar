using System;
using System.Collections.Generic;
using CampusBazaar.DSA.Models;

namespace CampusBazaar.DSA.DataStructures
{
    public class ResourceRepository
    {
        // Internal dictionary for O(1) lookups by ID: Key = ResourceId, Value = ResourceItem
        private readonly Dictionary<int, ResourceItem> _storage;
        private readonly object _syncLock = new();

        public ResourceRepository()
        {
            _storage = new Dictionary<int, ResourceItem>();
        }

        // O(1) Insertion; returns true if added, false if duplicate ID
        public bool AddResource(ResourceItem resource)
        {
            ArgumentNullException.ThrowIfNull(resource);

            lock (_syncLock)
            {
                if (!_storage.ContainsKey(resource.Id))
                {
                    _storage.Add(resource.Id, resource);
                    return true;
                }

                return false;
            }
        }

        // O(1) Instant Lookup by ID
        public ResourceItem? GetResourceById(int id)
        {
            lock (_syncLock)
            {
                return _storage.TryGetValue(id, out ResourceItem? resource) ? resource : null;
            }
        }

        // O(1) Removal
        public bool RemoveResource(int id)
        {
            lock (_syncLock)
            {
                return _storage.Remove(id);
            }
        }

        // Retrieve all resources for listing/displaying
        public List<ResourceItem> GetAllResources()
        {
            lock (_syncLock)
            {
                return new List<ResourceItem>(_storage.Values);
            }
        }
    }
}