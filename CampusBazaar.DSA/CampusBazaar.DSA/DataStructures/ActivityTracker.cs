using System;
using System.Collections.Generic;
using CampusBazaar.DSA.Models;

namespace CampusBazaar.DSA.DataStructures
{
    public class ActivityTracker
    {
        private readonly int _maxRecentViews;
        private readonly Queue<ResourceItem> _recentViews = new();
        private readonly Stack<string> _actionHistory = new();

        public ActivityTracker(int maxRecentViews = 5)
        {
            if (maxRecentViews <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRecentViews), "Max recent views must be greater than zero.");
            }

            _maxRecentViews = maxRecentViews;
        }

<<<<<<< HEAD
        // FIFO queue with deduplication by Id: re-viewed item moves to newest position
=======
        // FIFO queue: oldest view is dequeued if capacity is exceeded
>>>>>>> e32507a1925bc978590078e707f300e0af8b8793
        public void RecordView(ResourceItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

<<<<<<< HEAD
            var remaining = new List<ResourceItem>(_recentViews.Count);
            foreach (var existing in _recentViews)
            {
                if (existing.Id != item.Id)
                {
                    remaining.Add(existing);
                }
            }

            _recentViews.Clear();
            foreach (var existing in remaining)
            {
                _recentViews.Enqueue(existing);
            }

            while (_recentViews.Count >= _maxRecentViews)
=======
            if (_recentViews.Count >= _maxRecentViews)
>>>>>>> e32507a1925bc978590078e707f300e0af8b8793
            {
                _recentViews.Dequeue();
            }

            _recentViews.Enqueue(item);
            _actionHistory.Push($"Viewed [{item.CourseCode}] {item.Title}");
        }

        public List<ResourceItem> GetRecentViews()
        {
            return new List<ResourceItem>(_recentViews);
        }

        public void RecordAction(string actionDescription)
        {
            if (!string.IsNullOrWhiteSpace(actionDescription))
            {
                _actionHistory.Push(actionDescription.Trim());
            }
        }

        // LIFO stack: pops and returns the most recent action
        public string? UndoLastAction()
        {
            return _actionHistory.Count > 0 ? _actionHistory.Pop() : null;
        }

        public int ActionCount => _actionHistory.Count;
    }
}