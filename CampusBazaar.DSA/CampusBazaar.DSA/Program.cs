using System;
using System.Collections.Generic;
using CampusBazaar.DSA.Models;
using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Algorithms;
using CampusBazaar.DSA.Services;

namespace CampusBazaar.DSA
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("--- Campus Bazaar DSA Module: Verification (Days 4–8) ---\n");

            ResourceRepository repo = new ResourceRepository();
            Trie titleTrie = new Trie();
            ResourceDiscoveryService discovery = new ResourceDiscoveryService(repo, titleTrie);
            ActivityTracker tracker = new ActivityTracker(maxRecentViews: 2);

            ResourceItem note1 = new ResourceItem(101, "Data Structures Final Notes", "Comprehensive summary of trees and graphs.", "CS-201", "PDF", "Ali Khan")
            {
                DownloadCount = 15
            };
            ResourceItem note2 = new ResourceItem(102, "Database Systems Lab Manual", "SQL queries and normalization tasks.", "CS-302", "PDF", "Amna Haseeb")
            {
                DownloadCount = 42
            };
            ResourceItem note3 = new ResourceItem(103, "Calculus Formula Sheet", "Derivatives, integrals, and formulas.", "MTH-101", "TXT", "Sara Ahmed")
            {
                DownloadCount = 8
            };

            ResourceItem[] initialResources = { note1, note2, note3 };

            foreach (var item in initialResources)
            {
                discovery.AddResource(item);
            }

            // --- Day 4: Prefix Search ---
            Console.WriteLine("\n--- Day 4: Prefix Search ('dat') ---");
            foreach (var item in discovery.SearchByTitlePrefix("dat"))
            {
                Console.WriteLine($"  -> {item}");
            }

            // --- Day 5: Merge Sort & Filtering ---
            Console.WriteLine("\n--- Day 5: Sorted by Downloads (High to Low) ---");
            foreach (var item in ResourceSorter.SortByDownloadsDescending(initialResources))
            {
                Console.WriteLine($"  -> {item}");
            }

            Console.WriteLine("\n--- Day 5: Filtered by FileType 'PDF' ---");
            foreach (var item in ResourceSorter.FilterByFileType(initialResources, "PDF"))
            {
                Console.WriteLine($"  -> {item}");
            }

            // --- Day 6: Top-K Trending & Filter+Sort ---
            Console.WriteLine("\n--- Day 6: Top 2 Most Downloaded Resources ---");
            foreach (var item in discovery.GetTopDownloaded(initialResources, 2))
            {
                Console.WriteLine($"  -> {item}");
            }

            // --- Day 7: Queue (Recent Views, max 2) & Stack (Undo) ---
            Console.WriteLine("\n--- Day 7: Recording Views (Max 2 in Queue) ---");
            tracker.RecordView(note1);
            tracker.RecordView(note2);
            tracker.RecordView(note3);

            foreach (var item in tracker.GetRecentViews())
            {
                Console.WriteLine($"  Recent View -> {item}");
            }

            Console.WriteLine("\n--- Day 7: Undo Last Action (Stack LIFO) ---");
            string? undone1 = tracker.UndoLastAction();
            string? undone2 = tracker.UndoLastAction();
            Console.WriteLine($"  Undone 1: {undone1}");
            Console.WriteLine($"  Undone 2: {undone2}");

            // --- Day 8: Edge Cases & Boundaries ---
            Console.WriteLine("\n--- Day 8: Edge-Case & Boundary Checks ---");

            // Duplicate ID should be rejected without polluting Trie
            ResourceItem duplicateNote = new ResourceItem(101, "Duplicate Title", "Should not index.", "CS-201", "PDF", "Ali Khan")
            {
                DownloadCount = 99
            };
            discovery.AddResource(duplicateNote);
            Console.WriteLine($"  Duplicate ID search ('dup') count (expected 0): {discovery.SearchByTitlePrefix("dup").Count}");

            // topK = 0 -> should return 0 items
            int topZeroCount = discovery.GetTopDownloaded(initialResources, 0).Count;
            Console.WriteLine($"  Top 0 count (expected 0): {topZeroCount}");

            // topK > total items (10 > 3) -> should return all 3 items without error
            int topLargeCount = discovery.GetTopDownloaded(initialResources, 10).Count;
            Console.WriteLine($"  Top 10 count with 3 items (expected 3): {topLargeCount}");

            // Whitespace prefix -> should return 0 matches cleanly
            int blankPrefixCount = discovery.SearchByTitlePrefix("   ").Count;
            Console.WriteLine($"  Whitespace prefix count (expected 0): {blankPrefixCount}");

            // Filter with no matching course code -> should return 0 items cleanly
            int missingCourseCount = discovery.FilterAndSortByDownloads(initialResources, courseCode: "PHY-999").Count;
            Console.WriteLine($"  Non-existent course 'PHY-999' count (expected 0): {missingCourseCount}");

            // Drain remaining stack item, then test undo on an empty stack
            _ = tracker.UndoLastAction();
            string? emptyUndo = tracker.UndoLastAction();
            Console.WriteLine($"  Undo on empty stack (expected null): {emptyUndo ?? "<null - safe>"}");

            Console.WriteLine("\nDay 8 verification complete! Press any key to exit.");
            Console.ReadKey();
        }
    }
}