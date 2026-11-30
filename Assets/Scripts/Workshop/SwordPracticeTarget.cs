using UnityEngine;

namespace Kiva.Workshop
{
    internal sealed class SwordPracticeTarget : MonoBehaviour
    {
        internal int Hits { get; private set; }
        BoxCollider volume;
        Transform board;
        Renderer center;
        Material material;
        MaterialPropertyBlock ink;
        float flash;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color Amber = new Color(1f, .46f, .20f);

        public static SwordPracticeTarget Create(Transform parent)
        {
            var stand = new GameObject("大剑训练靶", typeof(SwordPracticeTarget));
            stand.transform.SetParent(parent, false);
            var target = stand.GetComponent<SwordPracticeTarget>();
            target.Build();
            return target;
        }

        void Build()
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ink = new MaterialPropertyBlock();
            Part(transform, PrimitiveType.Cylinder, "支座", new Vector3(0, .06f, 0), new Vector3(.72f, .06f, .72f),
                Quaternion.identity, new Color(.11f, .15f, .20f));
            Part(transform, PrimitiveType.Cube, "立柱", new Vector3(0, .56f, .04f), new Vector3(.115f, 1f, .115f),
                Quaternion.identity, new Color(.20f, .25f, .31f));
            board = new GameObject("靶面").transform;
            board.SetParent(transform, false);
            board.localPosition = Vector3.up * 1.05f;
            var round = Quaternion.Euler(90, 0, 0);
            Part(board, PrimitiveType.Cylinder, "外环", Vector3.zero, new Vector3(.84f, .045f, .84f), round, new Color(.14f, .2f, .28f));
            Part(board, PrimitiveType.Cylinder, "内环", new Vector3(0, 0, .047f), new Vector3(.64f, .014f, .64f), round, new Color(.77f, .83f, .86f));
            center = Part(board, PrimitiveType.Cylinder, "靶心", new Vector3(0, 0, .063f), new Vector3(.34f, .013f, .34f), round, Amber);
            volume = board.gameObject.AddComponent<BoxCollider>();
            volume.size = new Vector3(.84f, .84f, .18f);
            volume.isTrigger = true;
        }

        Renderer Part(Transform parent, PrimitiveType shape, string name, Vector3 position, Vector3 scale,
            Quaternion rotation, Color color)
        {
            var piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            piece.GetComponent<Collider>().enabled = false;
            piece.transform.SetParent(parent, false);
            piece.transform.SetLocalPositionAndRotation(position, rotation);
            piece.transform.localScale = scale;
            var renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            Paint(renderer, color);
            return renderer;
        }

        void Paint(Renderer renderer, Color color)
        {
            ink.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(ink);
        }

        public void ResetAt(Transform spawn, float distance = 1.9f)
        {
            Hits = 0;
            flash = 0;
            var forward = Vector3.ProjectOnPlane(spawn.forward, Vector3.up).normalized;
            var place = spawn.position + forward * distance;
            if (Physics.Raycast(place + Vector3.up * .75f, Vector3.down, out var floor, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                place = floor.point;
            transform.SetPositionAndRotation(place, Quaternion.LookRotation(-forward));
            board.localRotation = Quaternion.identity;
            Paint(center, Amber);
        }

        public bool Strike(Vector3 oldHeel, Vector3 oldTip, Vector3 heel, Vector3 tip, out Vector3 contact)
        {
            const float radius = .105f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(Vector3.Distance(oldHeel, heel), Vector3.Distance(oldTip, tip)) / radius), 1, 24);
            for (int i = 0; i <= steps; i++)
            {
                float time = i / (float)steps;
                var a = Vector3.Lerp(oldHeel, heel, time);
                var b = Vector3.Lerp(oldTip, tip, time);
                int bladeSteps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / radius));
                for (int j = 0; j <= bladeSteps; j++)
                {
                    var point = Vector3.Lerp(a, b, j / (float)bladeSteps);
                    var closest = volume.ClosestPoint(point);
                    if ((closest - point).sqrMagnitude > radius * radius) continue;
                    contact = closest;
                    Hits++;
                    flash = .34f;
                    return true;
                }
            }
            contact = default;
            return false;
        }

        void Update()
        {
            if (flash <= 0) return;
            flash = Mathf.Max(0, flash - Time.deltaTime);
            float weight = flash / .34f;
            board.localRotation = Quaternion.Euler(-18 * weight * Mathf.Cos((1 - weight) * 7), 0, 0);
            Paint(center, Color.Lerp(Amber, Color.white, weight));
        }

        void OnDestroy() => Destroy(material);
    }
}
