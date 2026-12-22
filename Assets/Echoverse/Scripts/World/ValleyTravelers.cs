using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Section 7.2 Population Scaling (> 12 residents):
    ///   Spawns 4 ambient alpine travelers / peddlers patrolling trails between Bell Square,
    ///   Orchard End, Mill Hill, and the South Bridge with off-camera LOD ticking (> 75m cheap step).
    ///   Zero LLM overhead; keeps core Ids[0..11] untouched while bringing total living population to 16.
    /// </summary>
    public sealed class ValleyTravelers : MonoBehaviour
    {
        public int TravelerCount => _agents.Count;

        sealed class Traveler
        {
            public Transform body;
            public Animator anim;
            public Vector3[] route;
            public int waypoint;
            public float speed;
            public float waitUntil;
        }

        readonly List<Traveler> _agents = new();
        float _lodTimer;

        public void Populate(GameObject template, ValleyTailor tailor)
        {
            if (!template || !tailor || _agents.Count > 0) return;

            var routes = new[]
            {
                new[] { new Vector3(88f, 0f, -72f), new Vector3(48f, 0f, -84f), new Vector3(12f, 0f, -110f), new Vector3(58f, 0f, -96f) },
                new[] { new Vector3(106f, 0f, -118f), new Vector3(92f, 0f, -90f), new Vector3(86f, 0f, -76f), new Vector3(104f, 0f, -98f) },
                new[] { new Vector3(-116f, 0f, -152f), new Vector3(-68f, 0f, -138f), new Vector3(-22f, 0f, -124f), new Vector3(-78f, 0f, -148f) },
                new[] { new Vector3(68f, 0f, -64f), new Vector3(34f, 0f, -38f), new Vector3(18f, 0f, -18f), new Vector3(50f, 0f, -46f) },
            };
            Color[] cloaks =
            {
                new Color32(84, 108, 92, 255),   // Alpine sage
                new Color32(138, 86, 54, 255),   // Russet leather
                new Color32(72, 84, 112, 255),   // Slate indigo
                new Color32(158, 126, 62, 255),  // Ochre wool
            };
            float[] heights = { 0.96f, 1.05f, 0.92f, 1.02f };

            for (int i = 0; i < routes.Length; i++)
            {
                var body = Instantiate(template, transform).transform;
                body.name = $"Traveler_{i}_Peddler";
                body.gameObject.SetActive(true);
                float h = heights[i];
                body.localScale = new Vector3(body.localScale.x * (h * (i % 2 == 0 ? 1.03f : 0.97f)), body.localScale.y * h, body.localScale.z * h);

                var pts = routes[i];
                for (int w = 0; w < pts.Length; w++)
                    pts[w].y = WorldTopology.SampleHeight(pts[w].x, pts[w].z);

                body.SetPositionAndRotation(pts[0], Quaternion.LookRotation((pts[1] - pts[0]).normalized));
                var anim = body.GetComponentInChildren<Animator>();
                if (anim) { anim.applyRootMotion = false; anim.SetBool("Grounded", true); }
                tailor.Fit(body, 13 + i, cloaks[i]);

                foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = true;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }

                _agents.Add(new Traveler
                {
                    body = body,
                    anim = anim,
                    route = pts,
                    waypoint = 1,
                    speed = 1.25f + i * 0.14f,
                });
            }
        }

        void Update()
        {
            if (_agents.Count == 0) return;
            var cam = Camera.main;
            Vector3 camPos = cam ? cam.transform.position : Vector3.zero;
            bool cheapTick = (_lodTimer += Time.deltaTime) >= 0.35f;
            if (cheapTick) _lodTimer = 0f;

            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i];
                if (!a.body) continue;
                float dist = cam ? Vector3.Distance(a.body.position, camPos) : 10f;
                bool far = dist > 75f;
                if (far && !cheapTick) continue;

                float dt = far ? 0.35f : Time.deltaTime;
                if (Time.time < a.waitUntil)
                {
                    if (a.anim) a.anim.SetFloat("Speed", 0f);
                    continue;
                }

                Vector3 target = a.route[a.waypoint];
                Vector3 delta = Vector3.ProjectOnPlane(target - a.body.position, Vector3.up);
                if (delta.magnitude < 1.1f)
                {
                    a.waypoint = (a.waypoint + 1) % a.route.Length;
                    a.waitUntil = Time.time + 2.0f + (i % 3) * 1.4f;
                    if (a.anim) a.anim.SetFloat("Speed", 0f);
                    continue;
                }

                Vector3 step = delta.normalized * (a.speed * dt);
                Vector3 next = a.body.position + step;
                next.y = WorldTopology.SampleHeight(next.x, next.z);
                a.body.position = next;
                a.body.rotation = Quaternion.Slerp(a.body.rotation, Quaternion.LookRotation(delta.normalized), dt * 4.5f);
                if (a.anim) a.anim.SetFloat("Speed", far ? 0.5f : 1.0f);
            }
        }
    }
}
