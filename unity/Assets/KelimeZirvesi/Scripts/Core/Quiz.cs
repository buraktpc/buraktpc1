// Question mode: every rung is the answer to a question. The questions and the ready-made levels
// come from unity/Tools/sorular (see LICENSE-sorular.txt for the sources). Turkish only.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KelimeZirvesi.Core
{
    public static class Quiz
    {
        /// Supplies "sorular-tr" (answer TAB kind TAB question) and "bolumler-tr" (letters TAB question numbers).
        public static Func<string, string> Source;
        static string[] questions, levels;

        static string[] Lines(string name) => (Source?.Invoke(name) ?? "").Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        static void Load()
        {
            if (levels != null && levels.Length > 0) return;
            questions = Lines("sorular-tr");
            levels = Lines("bolumler-tr");
        }

        public static int Count { get { Load(); return levels.Length; } }
        public static int QuestionCount { get { Load(); return questions.Length; } }

        /// The n-th level (from 1). After the last one it starts over.
        public static LevelData Level(int n)
        {
            Load();
            var row = levels[(Math.Max(1, n) - 1) % levels.Length].Split('\t');
            var picked = row[1].Split(',').Select(i => questions[int.Parse(i)].Split('\t')).ToArray();
            return new LevelData
            {
                id = n, world = 0, difficulty = "medium", letters = row[0].Select(c => c.ToString()).ToArray(),
                words = picked.Select(q => q[0]).ToArray(), clues = picked.Select(q => q[2]).ToArray(),
                bonus = new string[0], hearts = 5, freeHints = 1,
            };
        }
    }
}
