using System;
using System.Collections.Generic;
using CampusBazaar.DSA.Models;

namespace CampusBazaar.DSA.DataStructures
{
    public class ActivityTracker
    {
        private readonly object _syncLock = new();
        private readonly int _maxRecentViews;
        private readonly Queue<ResourceItem> _recentViews = new();
        private readonly Stack<string> _actionHistory = new();
        private readonly Dictionary<int, Queue<ResourceItem>> _userRecentViews = new();
        private readonly Dictionary<int, Stack<string>> _userActionHistory = new();

        public ActivityTracker(int maxRecentViews = 5)
        {
            if (maxRecentViews <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRecentViews), "Max recent views must be greater than zero.");
            }

            _maxRecentViews = maxRecentViews;
        }

        public void RecordView(ResourceItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            lock (_syncLock)
            {
                EnqueueView(_recentViews, item);
                _actionHistory.Push($"Viewed [{item.CourseCode}] {item.Title}");
            }
        }

        public void RecordViewForUser(int userId, ResourceItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (userId <= 0)
            {
                RecordView(item);
                return;
            }

            lock (_syncLock)
            {
                if (!_userRecentViews.TryGetValue(userId, out var queue))
                {
                    queue = new Queue<ResourceItem>();
                    _userRecentViews[userId] = queue;
                }

                EnqueueView(queue, item);
                RecordActionForUser(userId, $"Viewed [{item.CourseCode}] {item.Title}");
            }
        }

        public List<ResourceItem> GetRecentViews()
        {
            lock (_syncLock)
            {
                return new List<ResourceItem>(_recentViews);
            }
        }

        public List<ResourceItem> GetRecentViewsForUser(int userId)
        {
            if (userId <= 0)
            {
                return new List<ResourceItem>();
            }

            lock (_syncLock)
            {
                return _userRecentViews.TryGetValue(userId, out var queue)
                    ? new List<ResourceItem>(queue)
                    : new List<ResourceItem>();
            }
        }

        public void RecordAction(string actionDescription)
        {
            if (string.IsNullOrWhiteSpace(actionDescription))
                return;

            lock (_syncLock)
            {
                _actionHistory.Push(actionDescription.Trim());
            }
        }

        public void RecordActionForUser(int userId, string actionDescription)
        {
            if (string.IsNullOrWhiteSpace(actionDescription))
                return;

            if (userId <= 0)
            {
                RecordAction(actionDescription);
                return;
            }

            lock (_syncLock)
            {
                if (!_userActionHistory.TryGetValue(userId, out var stack))
                {
                    stack = new Stack<string>();
                    _userActionHistory[userId] = stack;
                }

                stack.Push(actionDescription.Trim());
            }
        }

        // Note: In-memory stack undo only clears the history entry; persistent DB changes are not reversed here.
        public string? UndoLastAction()
        {
            lock (_syncLock)
            {
                return _actionHistory.Count > 0 ? _actionHistory.Pop() : null;
            }
        }

        public string? UndoLastActionForUser(int userId)
        {
            if (userId <= 0)
                return null;

            lock (_syncLock)
            {
                if (_userActionHistory.TryGetValue(userId, out var stack) && stack.Count > 0)
                {
                    return stack.Pop();
                }

                return null;
            }
        }

        public int ActionCount
        {
            get
            {
                lock (_syncLock)
                {
                    return _actionHistory.Count;
                }
            }
        }

        public int GetActionCountForUser(int userId)
        {
            if (userId <= 0)
                return 0;

            lock (_syncLock)
            {
                return _userActionHistory.TryGetValue(userId, out var stack) ? stack.Count : 0;
            }
        }

        private void EnqueueView(Queue<ResourceItem> queue, ResourceItem item)
        {
            var remaining = new List<ResourceItem>(queue.Count);
            foreach (var existing in queue)
            {
                if (existing.Id != item.Id)
                {
                    remaining.Add(existing);
                }
            }

            queue.Clear();
            foreach (var existing in remaining)
            {
                queue.Enqueue(existing);
            }

            while (queue.Count >= _maxRecentViews)
            {
                queue.Dequeue();
            }

            queue.Enqueue(item);
        }
    }
}
