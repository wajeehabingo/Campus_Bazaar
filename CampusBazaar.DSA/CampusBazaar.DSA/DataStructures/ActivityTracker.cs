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

        // FIFO queue: oldest view is dequeued if capacity is exceeded
        public void RecordView(ResourceItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            if (_recentViews.Count >= _maxRecentViews)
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