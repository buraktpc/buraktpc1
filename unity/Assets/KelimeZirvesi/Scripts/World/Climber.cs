// Stage 4: the player's mountaineer (port of src/three/climber.ts). A Quaternius humanoid
// dressed by KZClimberBuilder, driven by an Animator whose state names are listed below.
// Movement is done here in code (root motion off): walk along ledges, step onto a ladder,
// climb it, step off onto the next ledge.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KelimeZirvesi.World
{
    public class Climber : MonoBehaviour
    {
        // Animator state names (built by KZClimberBuilder)
        public const string Idle = "Idle", Walk = "Walk", Climb = "Climb", Cheer = "Cheer", Dance = "Dance",
            Hit = "Hit", Fall = "Fall", Land = "Land", Look = "Look";

        public enum Leg { Walk, Step, Climb }

        public struct PathPoint
        {
            public Vector3 pos;
            public Leg mode;
            public Action onReach;
            public PathPoint(float x, float y, float z, Leg mode, Action onReach = null) { pos = new Vector3(x, y, z); this.mode = mode; this.onReach = onReach; }
        }

        enum State { Idle, Travel, React, Fallen, Celebrate }

        [Tooltip("Yaw pivot: 0 faces the ladder (+z), 180 faces the camera.")]
        public Transform turn;
        public Animator animator;
        [Tooltip("Shown circling the head after a fall.")]
        public GameObject dizzy;
        public float walkSpeed = 2.4f, stepSpeed = 1.6f, climbSpeed = 1.5f;

        const float FaceCamera = 180f, FaceLadder = 0f;
        static readonly int SpeedParam = Animator.StringToHash("Speed");

        readonly List<PathPoint> path = new List<PathPoint>();
        Action pathDone;
        Leg? leg;
        State state = State.Idle;
        string playing, oneShot;
        float yaw = FaceCamera, targetYaw = FaceCamera, lookTimer = 6, baseY, clock;

        public bool Busy => state == State.Travel;

        SummitScout scout;

        void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (dizzy != null) dizzy.SetActive(false);
            if (turn != null && Resources.Load<Shader>("Alpine/SummitScout") != null)
            {
                // Retain the authored rig for clip timing and the dizzy effect.
                foreach (var r in turn.GetComponentsInChildren<Renderer>(true))
                    if (dizzy == null || !r.transform.IsChildOf(dizzy.transform)) r.enabled = false;
                if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var guide = new GameObject("Summit Scout");
                guide.transform.SetParent(turn, false);
                scout = guide.AddComponent<SummitScout>();
            }
        }

        /// Cosmetics: recolours the outfit cloth (body, arms, legs), the scarf and the backpack.
        /// White means the original look. The cloth is painted on a grey copy of the outfit texture so
        /// the colour really changes; belts, boots, bracers and the skin keep their own colours.
        public void ChooseHero(string id)
        {
            if (scout != null) scout.Hero = id;
        }

        public void ApplyLook(Color outfit, Color scarf, Color pack, Color packTrim)
        {
            if (scout != null) { scout.Dress(outfit, scarf, pack, packTrim); return; }
            if (grayCloth == null) grayCloth = Resources.Load<Texture2D>("Tiles/ranger_gray");
            var mpb = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (dizzy != null && r.transform.IsChildOf(dizzy.transform)) continue;
                var mat = r.sharedMaterial;
                if (mat == null || !mat.HasProperty("_BaseColor")) continue;
                mpb.Clear();
                if (r is SkinnedMeshRenderer smr)
                {
                    string mesh = smr.sharedMesh != null ? smr.sharedMesh.name : "";
                    bool cloth = mesh.StartsWith("Male_Ranger_") && (mesh.EndsWith("_Body") || mesh.EndsWith("_Arms") || mesh.EndsWith("_Legs"));
                    if (!cloth) continue;
                    if (outfit != Color.white && grayCloth != null)
                    {
                        mpb.SetTexture("_BaseMap", grayCloth);
                        mpb.SetColor("_BaseColor", outfit);
                    }
                }
                else
                {
                    string m = mat.name;
                    Color? tint = m.StartsWith("Scarf") ? scarf : m.StartsWith("LeatherDark") ? packTrim : m.StartsWith("Leather") ? pack : (Color?)null;
                    if (tint == null) continue;
                    if (tint.Value != Color.white) mpb.SetColor("_BaseColor", tint.Value);
                }
                r.SetPropertyBlock(mpb);   // an empty block restores the material's own look
            }
        }
        Texture2D grayCloth;

        public void SetPosition(Vector3 p)
        {
            transform.localPosition = p;
            baseY = p.y;
            yaw = targetYaw = FaceCamera;
            path.Clear();
            pathDone = null;
            SetIdle();
        }

        /// Follow a route of walk/step/climb legs, then cheer and call `done`.
        public void Travel(List<PathPoint> route, Action done = null)
        {
            if (state == State.Travel)
            {
                // Do not drop the previous path or strand the stage coroutine.
                path.AddRange(route);
                pathDone += done;
                return;
            }
            path.Clear();
            path.AddRange(route);
            pathDone = done;
            state = State.Travel;
            leg = null;
            ShowDizzy(false);
        }

        public void CheerOnce() { state = State.React; targetYaw = FaceCamera; Play(Cheer, 0.2f, 1.2f, true); }
        public void Slip() { if (state == State.Travel) return; state = State.React; Play(Hit, 0.12f, 1.1f, true); }
        public void FallDown() { state = State.Fallen; targetYaw = FaceCamera; Play(Fall, 0.15f, 1f, true); Invoke(nameof(DizzyIfFallen), 0.9f); }
        public void Revive() { state = State.React; ShowDizzy(false); Play(Land, 0.3f, 1f, true); }
        public void Celebrate() { state = State.Celebrate; targetYaw = FaceCamera; Play(Dance, 0.25f, 1f, false); }
        public void SetIdle()
        {
            state = State.Idle;
            ShowDizzy(false);
            targetYaw = FaceCamera;
            Play(Idle, 0.3f);
            lookTimer = 5 + UnityEngine.Random.value * 4;
        }

        void DizzyIfFallen() { if (state == State.Fallen) ShowDizzy(true); }
        void ShowDizzy(bool on) { if (dizzy != null) dizzy.SetActive(on); }

        void Play(string name, float fade, float speed = 1f, bool once = false)
        {
            if (animator == null) return;
            animator.SetFloat(SpeedParam, speed);
            if (playing != name || once) animator.CrossFadeInFixedTime(name, fade, 0, 0f);
            playing = name;
            oneShot = once ? name : null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            clock += dt;
            if (state == State.Travel) StepPath(dt);
            else
            {
                var p = transform.localPosition;
                p.y += (baseY - p.y) * Mathf.Min(1, dt * 10);
                transform.localPosition = p;
                if (state == State.Idle)
                {
                    lookTimer -= dt;
                    if (lookTimer <= 0) { state = State.React; Play(Look, 0.4f, 1f, true); lookTimer = 7; }
                }
                // a one-shot reaction ended: back to idle
                if (oneShot != null && animator != null && !animator.IsInTransition(0))
                {
                    var info = animator.GetCurrentAnimatorStateInfo(0);
                    if (info.IsName(oneShot) && info.normalizedTime >= 1f && state == State.React) SetIdle();
                }
            }
            yaw = Mathf.LerpAngle(yaw, targetYaw, Mathf.Min(1, dt * 14));
            if (turn != null) turn.localRotation = Quaternion.Euler(0, yaw, 0);
            if (scout != null) scout.Pose(dt, playing, transform.localPosition.y, transform.localPosition.x);
            if (dizzy != null && dizzy.activeSelf) dizzy.transform.localRotation = Quaternion.Euler(0, clock * 230f, 0);
        }

        void StepPath(float dt)
        {
            if (path.Count == 0)
            {
                baseY = transform.localPosition.y;
                var cb = pathDone;
                pathDone = null;
                CheerOnce();
                cb?.Invoke();
                return;
            }
            var pt = path[0];
            if (leg != pt.mode)
            {
                leg = pt.mode;
                if (pt.mode == Leg.Climb) Play(Climb, 0.1f, 1.85f);
                else Play(Walk, 0.12f, pt.mode == Leg.Step ? 1.28f : 1.65f);
            }
            var pos = transform.localPosition;
            var d = pt.pos - pos;
            float dist = d.magnitude;
            float speed = pt.mode == Leg.Climb ? climbSpeed : pt.mode == Leg.Step ? stepSpeed : walkSpeed;
            // Keep the taller ledges quick to cross and catch up after consecutive solves.
            float pace = pt.mode == Leg.Climb ? 1.88f : 1.55f;
            float stepLen = speed * dt * pace * (path.Count > 8 ? 1.35f : 1f);
            if (pt.mode == Leg.Climb || pt.mode == Leg.Step) targetYaw = FaceLadder;
            else if (Mathf.Abs(d.x) > 0.05f) targetYaw = d.x > 0 ? 90f : -90f;
            if (dist <= stepLen)
            {
                transform.localPosition = pt.pos;
                path.RemoveAt(0);
                pt.onReach?.Invoke();
            }
            else transform.localPosition = pos + d / dist * stepLen;
        }
    }
}
