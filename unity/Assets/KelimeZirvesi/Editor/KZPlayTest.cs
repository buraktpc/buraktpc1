// Plays the real game scene in the editor and presses real buttons, for bugs that only show when windows follow
// each other. Run without -quit: Unity -batchmode -executeMethod KelimeZirvesi.EditorTools.KZPlayTest.Run
// It plays on the editor's own save, so keep a copy of that if it matters.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using KelimeZirvesi.Core;
using KelimeZirvesi.Game;
using KelimeZirvesi.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.EditorTools
{
    public static class KZPlayTest
    {
        const string Key = "KZPlayTest";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static IEnumerator steps;
        static double waitUntil, giveUp;
        static WheelPlayScreen screen;

        public static void Run()
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
            SessionState.SetBool(Key, true);
            Hook();                         // this project enters play mode without a domain reload
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (steps == null) { steps = Steps(); giveUp = EditorApplication.timeSinceStartup + 90; }
            if (EditorApplication.timeSinceStartup > giveUp) { Finish("süre doldu"); return; }
            if (EditorApplication.timeSinceStartup < waitUntil) return;
            try { if (!steps.MoveNext()) Finish(null); else if (steps.Current is double s) waitUntil = EditorApplication.timeSinceStartup + s; }
            catch (Exception e) { Finish((e.InnerException ?? e).Message); }
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(Key);
            Debug.Log(error == null ? "Oynanış testi: geçti." : "Oynanış testi: HATA: " + error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }

        static T Get<T>(string name) => (T)typeof(WheelPlayScreen).GetField(name, Any).GetValue(screen);
        static void Call(string name, params object[] args) => typeof(WheelPlayScreen).GetMethod(name, Any).Invoke(screen, args);
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); Debug.Log("Oynanış testi: tamam: " + what); }

        /// A finger on the button with this text, through the same events as on the phone.
        static void Press(string text)
        {
            var label = Get<VisualElement>("overlay").Query<Label>().Where(l => l.text == text).First();
            if (label == null) throw new Exception("düğme yok: " + text);
            var button = label.parent;
            Vector2 at = button.worldBound.center;
            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = at, button = 0, clickCount = 1 })) { down.target = button; button.SendEvent(down); }
            using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = at, button = 0, clickCount = 1 })) { up.target = button; button.SendEvent(up); }
        }

        static IEnumerator Steps()
        {
            yield return 2.0;
            while (IntroScreen.Showing) yield return 0.2;
            screen = UnityEngine.Object.FindAnyObjectByType<WheelPlayScreen>();
            yield return 1.0;
            Call("CloseOverlay");
            var eco = EconomyService.Instance;
            eco.Store.Update(d => d.inventory["chest:silver"] = 3);
            string collect = Strings.Get("eco.collect");

            var game = Get<LadderGame>("game");
            while (!game.Complete) game.AutoComplete();
            Call("ShowEnd", true);
            yield return 3.0;
            Press(collect);
            yield return 4.0;
            Check(Get<LadderGame>("game") != game, "bölüm sonu ödülü toplanıp sonraki bölüme geçildi");

            for (int i = 1; i <= 2; i++)
            {
                Call("OpenChest", ChestKind.silver);
                yield return 4.0;
                Press(collect);
                yield return 3.0;
                Check(!Get<bool>("holdHud") && Get<VisualElement>("overlay").Q("dismiss") != null, i + ". sandık toplanıp mağazaya dönüldü");
            }
        }
    }
}
