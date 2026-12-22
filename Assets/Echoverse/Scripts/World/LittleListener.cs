using UnityEngine;
using Newtonsoft.Json.Linq;

namespace Echoverse.World
{
    /// <summary>
    /// Phase 8 upgraded Echo ("Little Listener"):
    ///   - Sculpted alpine woodland companion (layered fur coat, cream mask, scarf & brass bell, feathered ear tufts, layered plume)
    ///   - Autonomous states: Idle, Listening, Processing, Success, Confused, Scared, Joyful, Sleeping
    ///   - Reacts to Audio AI energy, command success/rejection, weather/thunder, speaker emotion, and extended silence
    /// </summary>
    public sealed class LittleListener : MonoBehaviour
    {
        public enum EchoState { Offline, Muted, Idle, Listening, Success, Confused, Scared, Joyful, Sleeping }
        public EchoState State { get; private set; } = EchoState.Idle;
        public Vector3 WorldAnchor { get; private set; }

        ValleyAI link;
        WorldSimulationCore core;
        Transform root, bodyGroup, eyes, left, right, tail, collarBell;
        Material fur, furDark, ink, cream, scarf, brass, glow;
        float pulse, energy, hopPhase, spinAngle, idleSilence, sleepBlend;
        string heard, lastCmd;
        int applied;

        Material Coat(Color tint, float smooth = 0.24f, float emissive = 0.14f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color = tint;
            m.SetFloat("_Smoothness", smooth);
            if (emissive > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", tint * emissive);
            }
            return m;
        }

        Transform Shape(Transform parent, string label, Material m, Vector3 pos, Vector3 size, float tilt = 0, PrimitiveType kind = PrimitiveType.Sphere)
        {
            var part = GameObject.CreatePrimitive(kind);
            part.name = label;
            var collider = part.GetComponent<Collider>();
            if (collider) { collider.enabled = false; Destroy(collider); }
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var t = part.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = size;
            t.localRotation = Quaternion.Euler(0, 0, tilt);
            return t;
        }

        void Start()
        {
            link = GetComponent<ValleyAI>();
            if (link) link.OnSound += Respond;
            core = WorldEngineHub.Instance?.Core;

            root = new GameObject("Echo - Little Listener").transform;
            root.SetParent(transform, false);
            bodyGroup = new GameObject("Body").transform;
            bodyGroup.SetParent(root, false);

            fur = Coat(new Color(.065f, .245f, .265f), 0.28f, 0.12f);
            furDark = Coat(new Color(.035f, .135f, .155f), 0.22f, 0.08f);
            cream = Coat(new Color(.98f, .86f, .62f), 0.20f, 0.10f);
            scarf = Coat(new Color(.64f, .20f, .14f), 0.18f, 0.04f); // alpine wool scarf
            brass = Coat(new Color(.90f, .68f, .24f), 0.72f, 0.12f); // brass collar bell
            ink = Coat(new Color(.012f, .025f, .04f), 0.86f, 0.0f);
            glow = Coat(Color.white, 0.65f, 0.6f);

            // Sculpted body & alpine cloak scarf
            Shape(bodyGroup, "Coat", fur, new(0, -.07f, 0), new(.235f, .285f, .215f));
            Shape(bodyGroup, "Bib", cream, new(0, -.088f, -.052f), new(.175f, .205f, .148f));
            Shape(bodyGroup, "Scarf", scarf, new(0, -.005f, 0), new(.245f, .062f, .225f), 0f, PrimitiveType.Cylinder);
            Shape(bodyGroup, "ScarfTail", scarf, new(.085f, -.085f, -.085f), new(.065f, .14f, .035f), -22f);
            collarBell = Shape(bodyGroup, "BrassBell", brass, new(0, -.052f, -.115f), Vector3.one * .052f);

            // Expressive head + mask + eyes
            Shape(bodyGroup, "Face", fur, new(0, .062f, 0), new(.34f, .275f, .258f));
            eyes = new GameObject("Blink").transform;
            eyes.SetParent(bodyGroup, false);
            eyes.localPosition = new(0, .058f, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                var ear = new GameObject("Ear").transform;
                ear.SetParent(bodyGroup, false);
                ear.localPosition = new(.092f * s, .148f, 0);
                if (s < 0) left = ear; else right = ear;
                Shape(ear, "Tuft", furDark, new(0, .092f, 0), new(.092f, .255f, .075f));
                Shape(ear, "Inner ear", glow, new(0, .096f, -.020f), new(.048f, .178f, .042f));
                Shape(ear, "Tip", cream, new(0, .205f, 0), new(.045f, .062f, .042f));
                Shape(bodyGroup, "Mask", cream, new(.060f * s, .048f, -.090f), new(.166f, .148f, .095f));
                Shape(bodyGroup, "Brow", furDark, new(.066f * s, .098f, -.115f), new(.088f, .026f, .04f), s * 14f);
                Shape(eyes, "Eye", ink, new(.064f * s, 0, -.129f), new(.066f, .084f, .038f));
                Shape(eyes, "Catchlight", cream, new(.064f * s - .009f, .018f, -.148f), Vector3.one * .018f);
                Shape(bodyGroup, "Foot", ink, new(s * .055f, -.195f, -.025f), new(.066f, .052f, .092f));
                Shape(bodyGroup, "Wing", furDark, new(s * .120f, -.076f, -.014f), new(.062f, .142f, .112f), s * 22);
            }
            Shape(bodyGroup, "Nose", ink, new(0, .020f, -.142f), new(.038f, .025f, .020f));
            Shape(bodyGroup, "PulseCrystal", glow, new(0, -.108f, -.122f), new(.052f, .068f, .048f));

            // Layered glowing plume tail
            tail = new GameObject("Plume").transform;
            tail.SetParent(bodyGroup, false);
            tail.localPosition = new(.125f, -.13f, .095f);
            tail.localRotation = Quaternion.Euler(0, 0, -52);
            Shape(tail, "Base", fur, new(0, .10f, 0), new(.115f, .24f, .108f));
            Shape(tail, "Mid", furDark, new(0, .22f, 0), new(.098f, .18f, .092f));
            Shape(tail, "Tip", glow, new(0, .31f, 0), new(.078f, .095f, .078f));
        }

        void Respond(JObject e)
        {
            heard = (string)e["label"] ?? "";
            lastCmd = heard;
            pulse = 2.8f;
            idleSilence = 0f;
            bool didApply = e.Value<bool>("applied");
            applied = link.Applied;
            if (heard.Contains("thunder") || heard.Contains("glass") || heard.Contains("rockfall"))
            {
                State = EchoState.Scared;
            }
            else if (heard.Contains("wind"))
            {
                spinAngle = 360f;
                State = EchoState.Success;
            }
            else if (heard.Contains("clap") || heard.Contains("aurora") || heard.Contains("music") || heard.Contains("laugh"))
            {
                hopPhase = 1.0f;
                State = EchoState.Joyful;
            }
            else if (didApply)
            {
                State = EchoState.Success;
                hopPhase = 0.6f;
            }
            else
            {
                State = EchoState.Confused;
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!root || !cam || !link) return;
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            pulse = Mathf.Max(0f, pulse - dt);
            energy = Mathf.MoveTowards(energy, Mathf.Clamp01(link.Level * 9f), dt * 6f);
            hopPhase = Mathf.Max(0f, hopPhase - dt * 1.4f);
            spinAngle = Mathf.MoveTowards(spinAngle, 0f, dt * 480f);

            if (energy > 0.12f || pulse > 0f) idleSilence = 0f;
            else idleSilence += dt;

            bool stormy = core != null && (core.LightningFlash > 0.12f || core.HailIntensity > 0.35f);
            bool lateNight = core != null && (core.TimeOfDayHours < 4.5f || core.TimeOfDayHours > 23f);

            if (!link.AudioOnline) State = EchoState.Offline;
            else if (stormy && pulse <= 0f) State = EchoState.Scared;
            else if (pulse <= 0f)
            {
                if (idleSilence > 35f || lateNight) State = EchoState.Sleeping;
                else State = link.Listening ? EchoState.Listening : EchoState.Muted;
            }

            sleepBlend = Mathf.MoveTowards(sleepBlend, State == EchoState.Sleeping ? 1f : 0f, dt * 1.5f);
            float lift = Mathf.Sin(t * (State == EchoState.Sleeping ? 1.1f : 2.5f));
            float hop = Mathf.Sin(hopPhase * Mathf.PI) * 0.12f;
            float depth = 2.45f;
            float swayX = Mathf.Sin(t * 0.6f) * 0.010f;
            root.position = cam.ViewportToWorldPoint(new Vector3(.73f + swayX, .34f + .014f * lift + .024f * energy + hop * 0.25f, depth));
            WorldAnchor = root.position;
            root.localScale = Vector3.one * (depth * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f) * .50f);
            float fearTilt = State == EchoState.Scared ? 12f : 0f;
            root.rotation = cam.transform.rotation * Quaternion.Euler(3 * lift - fearTilt, 13 + 6 * Mathf.Sin(t) + spinAngle, 5 * Mathf.Sin(t * 1.7f) + pulse * 3);

            // Ears respond directly to state (pinned back when scared/sleeping, perked when listening)
            float opening = State switch
            {
                EchoState.Scared => 58f,
                EchoState.Sleeping => 54f,
                EchoState.Listening => 14f,
                EchoState.Joyful => 10f,
                _ => 42f,
            };
            left.localRotation = Quaternion.Euler(0, 0, opening + lift * 6 - 16 * energy);
            right.localRotation = Quaternion.Euler(0, 0, -opening + lift * 4 + 15 * energy);

            // Natural blinking or drowsy closed eyes
            float blink = Mathf.Clamp(Mathf.Abs(Mathf.Repeat(t, 4.1f) - .15f) * 10f, .06f, 1f);
            eyes.localScale = new(1f, Mathf.Lerp(blink, 0.10f, sleepBlend), 1f);
            tail.localRotation = Quaternion.Euler(0, 0, -52 + (State == EchoState.Joyful ? 22f : 12f) * Mathf.Sin(t * (State == EchoState.Joyful ? 7f : 2.2f)));
            if (collarBell) collarBell.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 5f) * (energy * 20f + 4f));

            Color c = State switch
            {
                EchoState.Offline => Color.gray,
                EchoState.Success => new Color(.30f, 1f, .58f),
                EchoState.Joyful => new Color(.35f, .95f, 1f),
                EchoState.Scared => new Color(1f, .42f, .10f),
                EchoState.Confused => new Color(.98f, .78f, .24f),
                EchoState.Listening => new Color(.08f, .86f, 1f),
                EchoState.Sleeping => new Color(.32f, .42f, .58f),
                _ => new Color(.58f, .40f, .26f),
            };
            glow.color = c;
            glow.SetColor("_EmissionColor", c * (.45f + energy * 3.0f + pulse * .48f));
        }

        void OnGUI()
        {
            if (!root || !link || Event.current.type != EventType.Repaint || link.HideAllWorldUI) return;
            var label = pulse > 0 && !string.IsNullOrEmpty(heard) ? heard.Replace('_', ' ') :
                State switch
                {
                    EchoState.Offline => "Echo offline",
                    EchoState.Listening => "F7 · Listening",
                    EchoState.Sleeping => "Echo · Sleeping",
                    EchoState.Scared => "Echo · Alert!",
                    EchoState.Joyful => "Echo · Happy",
                    _ => "F7 · Muted",
                };
            var old = GUI.color;
            GUI.color = new Color(.045f, .075f, .095f, .82f);
            var r = new Rect(Screen.width * .73f - 76, Screen.height * .735f, 152, 24);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(.98f, .93f, .78f, 1f);
            GUI.Label(r, label, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11 });
            GUI.color = old;
        }

        void OnDestroy()
        {
            if (link) link.OnSound -= Respond;
            if (root) Destroy(root.gameObject);
            foreach (var m in new[] { fur, furDark, ink, cream, scarf, brass, glow }) if (m) Destroy(m);
        }
    }
}
