// Stage 4: owns the 3D world of the play screen (port of src/three/stage.ts and the climb
// routes of src/app/game.ts): the word tower, the climber and the vertical follow camera.
// The camera fits the tower's width to the screen and shifts its projection so the climber
// sits in the visible gap between the HUD (top) and the letter wheel (bottom).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace KelimeZirvesi.World
{
    public class WorldStage : MonoBehaviour
    {
        public Tower3D tower;
        public Climber climber;
        public Camera cam;

        [Header("Framing")]
        [Tooltip("Share of the screen covered by the HUD at the top and the controls at the bottom (recomputed from the screen at runtime).")]
        [Range(0, 0.5f)] public float topInset = 0.10f;
        [Range(0, 0.6f)] public float bottomInset = 0.35f;
        [Tooltip("Where the climber stands inside the visible gap (0 = bottom edge, 1 = top edge).")]
        [Range(0.05f, 0.5f)] public float climberAnchor = 0.08f;
        [Tooltip("Distance from the HUD down to the climber's feet, in 1080-wide panel units.")]
        public float climberBelowHud = 858f;
        [Tooltip("World width that must fit across the screen.")]
        public float fitWidth = 7.8f;
        public float minDistance = 11f;
        public float followSpeed = 2.5f;

        void Start()
        {
            // The painted valley includes the ground and distant forest.
            foreach (var child in new[] { "Snow Ground", "Scenery" })
            {
                var old = transform.Find(child);
                if (old != null) old.gameObject.SetActive(false);
            }
            RenderSettings.fogColor = new Color(0.75f, 0.87f, 0.99f);
            RenderSettings.ambientSkyColor = new Color(0.71f, 0.85f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.77f, 0.97f);
            var key = RenderSettings.sun;
            if (key == null) key = FindFirstObjectByType<Light>();
            if (key != null) key.color = new Color(1f, 0.94f, 0.84f);
        }

        float camY, camTargetY;
        int lastW, lastH;

        public event Action ClimbStep;   // fired on each rung of a ladder (sound hook)

        public static float FocusY(int rung) => Tower3D.RungY(rung);   // the climber's standing height

        public void LoadLevel(string[] words, Func<int, int, string> letter)
        {
            StopAllCoroutines();
            tower.Build(words, letter);
            tower.SetActive(0);
            climber.SetPosition(new Vector3(Tower3D.LadderX, 0, Tower3D.ClimbZ));
            camTargetY = camY = FocusY(-1);
            UpdateCamera(true);
        }

        /// A word was solved: fill its rung and, if the climber can advance, climb to `to`.
        public void Solved(int index, int from, int to, int active, bool complete, Action finished)
        {
            tower.Solve(index);
            tower.SetActive(active);
            if (to > from) StartCoroutine(ClimbLater(from, to, complete, finished));
            else if (complete) StartCoroutine(FinishLater(finished));
        }

        public void Revealed(int index, int pos) => tower.Reveal(index, pos, TileState.Hint);

        public void Wrong(int active, bool failed)
        {
            tower.Shake(active);
            if (failed) climber.FallDown();
            else climber.Slip();
        }

        IEnumerator ClimbLater(int from, int to, bool complete, Action finished)
        {
            yield return new WaitForSeconds(0.16f);
            camTargetY = FocusY(to);
            bool done = false;
            climber.Travel(Route(from, to), () => done = true);
            while (!done) yield return null;
            if (complete) yield return Finish(finished);
        }

        IEnumerator FinishLater(Action finished) { yield return Finish(finished); }

        /// Last word found: climb onto the summit and celebrate.
        IEnumerator Finish(Action finished)
        {
            camTargetY = tower.SummitY;
            yield return new WaitForSeconds(0.22f);
            int n = tower.Count;
            var path = Route(n - 1, n);
            path.Add(new Climber.PathPoint(0.3f, tower.SummitY, -0.19f, Climber.Leg.Walk));
            bool done = false;
            climber.Travel(path, () => done = true);
            while (!done) yield return null;
            climber.Celebrate();
            yield return new WaitForSeconds(0.66f);
            finished?.Invoke();
        }

        /// All waypoints stay on the same vertical axis, even across pre-solved words.
        List<Climber.PathPoint> Route(int from, int to)
        {
            var pts = new List<Climber.PathPoint>();
            for (int k = from + 1; k <= to; k++)
            {
                float y0 = tower.StandY(k - 1), y1 = tower.StandY(k);
                int steps = Mathf.Max(2, Mathf.RoundToInt((y1 - y0) / 0.6f));
                for (int s = 1; s <= steps; s++)
                    pts.Add(new Climber.PathPoint(Tower3D.LadderX, Mathf.Lerp(y0, y1, s / (float)steps),
                        Tower3D.ClimbZ, Climber.Leg.Climb, () => ClimbStep?.Invoke()));
            }
            return pts;
        }

        void LateUpdate() => UpdateCamera(false);

        void UpdateCamera(bool snap)
        {
            if (cam == null) return;
            bool resized = Screen.width != lastW || Screen.height != lastH || snap;
            if (resized)
            {
                lastW = Screen.width; lastH = Screen.height;
                if (Application.isPlaying) KelimeZirvesi.UI.PortraitRoot.Insets(out topInset, out bottomInset);
                // shift the image up so the scene's centre sits between HUD and wheel
                cam.ResetProjectionMatrix();
                var p = cam.projectionMatrix;
                p.m12 = -(bottomInset - topInset);
                cam.projectionMatrix = p;
            }
            // Do not jump ahead of the climber when several answers arrive together.
            float followY = climber.Busy ? Mathf.Min(camTargetY, climber.transform.localPosition.y + 0.45f) : camTargetY;
            camY = snap ? camTargetY : Mathf.Lerp(camY, followY, 1 - Mathf.Exp(-followSpeed * 1.38f * Time.deltaTime));
            float aspect = cam.aspect;
            float visibleH = Mathf.Max(0.1f, 1 - topInset - bottomInset);
            float tanHalf = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2);
            float distW = fitWidth / (2 * tanHalf * aspect);
            float distH = 6.8f / (2 * tanHalf * visibleH);
            float dist = Mathf.Max(distW, distH, minDistance);
            // keep the climber low in the gap so the ledges above stay in view
            float gapH = 2 * dist * tanHalf * visibleH;
            // The row being solved belongs right under the question box, also on tall phones: the climber
            // stands a fixed distance (panel units) below the HUD, and the extra room goes underneath.
            float gapPx = visibleH * 1080f / aspect;
            float anchor = Mathf.Max(climberAnchor, 1 - climberBelowHud / gapPx);
            float y = camY + (0.5f - anchor) * gapH;
            cam.transform.position = new Vector3(1.0f, y + 0.8f, -dist);
            cam.transform.LookAt(new Vector3(0.2f, y - 0.3f, 0));
            tower.FrameValley(cam, camY, topInset, bottomInset);
        }
    }
}
