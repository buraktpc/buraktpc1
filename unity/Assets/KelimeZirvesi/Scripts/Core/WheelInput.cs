// Letter wheel input, engine-free so it can be unit tested.
// Drag: press a letter, slide over others, release to submit.
// Slide back onto the previous letter to undo the last one.
// Tap: press and release on one letter without sliding; the letter stays selected and
// further taps add letters (tapping the last one removes it) until SubmitTap or Clear.
using System;
using System.Collections.Generic;

namespace KelimeZirvesi.Core
{
    public enum WheelChange { None, Added, Removed }

    public class WheelInput
    {
        /// Letters in display order (slot 0 at the top, clockwise).
        public string[] Letters { get; private set; }
        /// Order[slot] = index of that letter in the level's original letter array.
        public int[] Order { get; private set; }
        readonly List<int> path = new List<int>();
        bool moved;

        public IReadOnlyList<int> Path => path;
        public bool Dragging { get; private set; }
        public bool Tapping => !Dragging && path.Count > 0;
        public int Count => Letters.Length;

        public WheelInput(string[] letters)
        {
            Letters = (string[])letters.Clone();
            Order = new int[letters.Length];
            for (int i = 0; i < Order.Length; i++) Order[i] = i;
        }

        public string Word
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (int s in path) sb.Append(Letters[s]);
                return sb.ToString();
            }
        }

        public bool Selected(int slot) => path.Contains(slot);
        int Last => path.Count > 0 ? path[path.Count - 1] : -1;

        public WheelChange Press(int slot)
        {
            if (slot < 0 || slot >= Letters.Length) return WheelChange.None;
            if (Tapping)
            {
                if (slot == Last) { path.RemoveAt(path.Count - 1); return WheelChange.Removed; }
                if (path.Contains(slot)) return WheelChange.None;
                path.Add(slot);
                Dragging = true; moved = false;
                return WheelChange.Added;
            }
            path.Clear();
            path.Add(slot);
            Dragging = true; moved = false;
            return WheelChange.Added;
        }

        public WheelChange Move(int slot)
        {
            if (!Dragging || slot < 0 || slot >= Letters.Length || slot == Last) return WheelChange.None;
            if (path.Count >= 2 && slot == path[path.Count - 2])
            {
                path.RemoveAt(path.Count - 1);
                moved = true;
                return WheelChange.Removed;
            }
            if (path.Contains(slot)) return WheelChange.None;
            path.Add(slot);
            moved = true;
            return WheelChange.Added;
        }

        /// Ends a drag. Returns the word to submit, or null when the press was a tap
        /// (the selection is kept for tap entry) or nothing was dragged.
        public string Release()
        {
            if (!Dragging) return null;
            Dragging = false;
            if (!moved) return null;
            string w = Word;
            path.Clear();
            return w;
        }

        public string SubmitTap()
        {
            string w = Word;
            Clear();
            return w;
        }

        public void Clear() { path.Clear(); Dragging = false; moved = false; }

        /// Reorders the letters (always to a different arrangement when one exists) and clears the selection.
        public void Shuffle(Random rng)
        {
            Clear();
            int n = Letters.Length;
            if (n < 2) return;
            var before = string.Join("|", Letters);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                for (int i = n - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (Letters[i], Letters[j]) = (Letters[j], Letters[i]);
                    (Order[i], Order[j]) = (Order[j], Order[i]);
                }
                if (string.Join("|", Letters) != before) return;
            }
        }

        /// Display slot of a letter given by its index in the level's original letters (-1 if none).
        public int SlotOfOriginal(int original) => Array.IndexOf(Order, original);

        // ---- geometry (y grows downwards, as in UI coordinates) ----

        /// Centre of a slot relative to the wheel centre; slot 0 at the top, clockwise.
        public static void SlotPosition(int slot, int count, float radius, out float x, out float y)
        {
            double a = -Math.PI / 2 + 2 * Math.PI * slot / count;
            x = (float)(Math.Cos(a) * radius);
            y = (float)(Math.Sin(a) * radius);
        }

        /// Slot under a point (relative to the wheel centre), or -1. The hit circle is
        /// smaller than the tile so a diagonal swipe does not clip a neighbour.
        public static int HitTest(float px, float py, int count, float radius, float hitRadius)
        {
            int best = -1; float bestD = hitRadius * hitRadius;
            for (int i = 0; i < count; i++)
            {
                SlotPosition(i, count, radius, out float x, out float y);
                float d = (px - x) * (px - x) + (py - y) * (py - y);
                if (d <= bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// Ring radius and tile size for a wheel of the given diameter, so tiles never overlap.
        public static void Metrics(float diameter, int count, out float ringRadius, out float tileSize)
        {
            ringRadius = diameter * 0.33f;
            float chord = count > 1 ? 2f * ringRadius * (float)Math.Sin(Math.PI / count) : diameter;
            tileSize = Math.Min(diameter * 0.27f, chord * 0.86f);
        }
    }
}
