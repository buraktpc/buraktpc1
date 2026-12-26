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
            if (steps == null) { steps = Steps(); giveUp = EditorApplication.timeSinceStartup + 130; }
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
        static void Press(string text, VisualElement inside = null)
        {
            var label = (inside ?? Get<VisualElement>("overlay")).Query<Label>().Where(l => l.text == text).First();
            if (label == null) throw new Exception("düğme yok: " + text);
            var button = label.parent;
            Vector2 at = button.worldBound.center;
            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = at, button = 0, clickCount = 1 })) { down.target = button; button.SendEvent(down); }
            using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = at, button = 0, clickCount = 1 })) { up.target = button; button.SendEvent(up); }
        }

        /// Pictures of the 9:16 screen when KZ_SHOTS names a folder (batch mode has no screen, so both layers go to textures).
        static readonly int Tall = int.TryParse(Environment.GetEnvironmentVariable("KZ_SHOT_H"), out int tall) ? tall : 1920;
        static RenderTexture worldTex, uiTex;
        static readonly string shots = Environment.GetEnvironmentVariable("KZ_SHOTS");
        static void PrepareShots()
        {
            if (string.IsNullOrEmpty(shots)) return;
            worldTex = new RenderTexture(1080, Tall, 24); uiTex = new RenderTexture(1080, Tall, 24);
            Camera.main.targetTexture = worldTex;
            PortraitRoot.TestHeight = Tall;
            var panel = screen.GetComponent<UIDocument>().panelSettings;
            panel.targetTexture = uiTex; panel.clearColor = true; panel.colorClearValue = Color.clear;
        }
        static Color[] Pixels(RenderTexture rt)
        {
            var old = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = old;
            return t.GetPixels();
        }
        static void Shot(string name)
        {
            if (string.IsNullOrEmpty(shots)) return;
            Camera.main.Render();
            Color[] w = Pixels(worldTex), u = Pixels(uiTex);
            for (int i = 0; i < w.Length; i++) { var c = u[i] + w[i] * (1 - u[i].a); c.a = 1; w[i] = c; }
            var t = new Texture2D(1080, Tall, TextureFormat.RGBA32, false); t.SetPixels(w);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(shots, name + ".png"), t.EncodeToPNG());
        }

        static IEnumerator Steps()
        {
            yield return 2.0;
            while (IntroScreen.Showing) yield return 0.2;
            screen = UnityEngine.Object.FindAnyObjectByType<WheelPlayScreen>();
            PrepareShots();
            yield return 1.5;
            var home = Get<VisualElement>("home");
            Check(home != null && home.Q("mode-Quiz") != null && home.Q("mode-Adventure") != null, "açılışta mod kartları görünüyor");
            Shot("acilis");
            Press(Strings.Get("eco.mode.play"), home.Q("mode-Adventure"));
            yield return 0.5;
            Check(Get<VisualElement>("home") == null && Get<LadderGame>("game").Level.clues == null, "Macera kartı macerayı açtı");
            yield return 1.5;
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

            // question mode: the question follows the blue row, the reward opens the next level
            Call("CloseOverlay");
            int adventure = Get<int>("adventureLevel"), solved = eco.Store.Data.quizSolved;
            Call("ShowModes");
            yield return 1.0;
            Shot("modlar");
            yield return 1.0;
            Call("GoBack");
            Check(Get<VisualElement>("home") == null, "geri tuşu oyuna döndürdü");
            // the other languages have no question card
            var field = typeof(WheelPlayScreen).GetField("language", Any); var was = field.GetValue(screen);
            field.SetValue(screen, Lang.en); Strings.Ui = Lang.en;
            Call("ShowModes");
            yield return 1.0;
            Shot("en");
            Check(Get<VisualElement>("home").Q("mode-Quiz") == null, "İngilizcede soru kartı yok");
            Call("GoBack");
            field.SetValue(screen, was); Strings.Ui = (Lang)was;
            Call("ShowModes");
            yield return 1.0;
            Press(Strings.Get("eco.mode.play"), Get<VisualElement>("home").Q("mode-Quiz"));
            yield return 3.0;
            var quiz = Get<LadderGame>("game");
            var question = Get<Label>("quizText");
            Check(quiz.Level.clues[0].Equals(question.userData) && question.worldBound.height > 20, "soru ekranda");
            Shot("soru");
            // the longest question must fit
            string shortOne = quiz.Level.clues[0];
            quiz.Level.clues[0] = "Atasözü ____ " + new string('x', 3) + " bir sözcüğü veya kavramı kabul edilenin dışında başka anlamlara gelecek biçimde kullanma";
            Call("RefreshLadder");
            yield return 0.8;
            Shot("uzun");
            Check(question.worldBound.height < 230, "en uzun soru kutuya sığıyor");
            quiz.Level.clues[0] = shortOne;
            Call("RefreshLadder");
            yield return 1.0;
            Call("OnWord", quiz.Words[0]);
            yield return 2.0;
            Check(quiz.Level.clues[1].Equals(question.userData), "doğru cevaptan sonra sıradaki soru geldi");
            Shot("soru2");
            for (int k = 1; k < quiz.Words.Length; k++) { Call("OnWord", quiz.Words[k]); yield return 1.5; if (k == quiz.Words.Length - 2) Shot("soru3"); }
            Shot("zirve");
            for (int k = 0; k < 40 && !Get<bool>("holdHud"); k++) yield return 0.25;
            yield return 2.0;
            Shot("soru-sonu");
            yield return 1.0;
            Press(collect);
            yield return 4.0;
            Check(eco.Store.Data.quizSolved == solved + 1 && Get<LadderGame>("game").Level.id == solved + 2, "soru bölümü bitti, ilerleme kaydedildi, sıradaki açıldı");
            Call("BackToAdventure");
            yield return 1.0;
            Check(Get<LadderGame>("game").Level.id == adventure && Get<VisualElement>("quizBox").resolvedStyle.display == DisplayStyle.None, "maceraya dönüldü, soru kutusu kapandı");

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
