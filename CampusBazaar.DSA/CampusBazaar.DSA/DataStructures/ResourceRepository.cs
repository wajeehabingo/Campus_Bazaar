using System;
using System.Collections.Generic;
using CampusBazaar.DSA.Models;

namespace CampusBazaar.DSA.DataStructures
{
    public class ResourceRepository
    {
        // Internal dictionary for O(1) lookups by ID: Key = ResourceId, Value = ResourceItem
        private readonly Dictionary<int, ResourceItem> _storage;

        public ResourceRepository()
        {
            _storage = new Dictionary<int, ResourceItem>();
        }

        // O(1) Insertion; returns true if added, false if duplicate ID
        public bool AddResource(ResourceItem resource)
        {
            ArgumentNullException.ThrowIfNull(resource);

            if (!_storage.ContainsKey(resource.Id))
            {
                _storage.Add(resource.Id, resource);
                Console.WriteLine($"[Success] Added: {resource.Title}");
                return true;
            }

            Console.WriteLine($"[Error] Resource with ID {resource.Id} already exists!");
            return false;
        }

        // O(1) Instant Lookup by ID
        public ResourceItem? GetResourceById(int id)
        {
            if (_storage.TryGetValue(id, out ResourceItem? resource))
            {
                return resource;
            }

            return null;
        }

        // O(1) Removal
        public bool RemoveResource(int id)
        {
            if (_storage.ContainsKey(id))
            {
                _storage.Remove(id);
                return true;
            }

            return false;
        }

        // Retrieve all resources for listing/displaying
        public List<ResourceItem> GetAllResources()
        {
            return new List<ResourceItem>(_storage.Values);
        }
    }
}