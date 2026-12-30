using UnityEngine;
using UnityEngine.UI;

namespace FPSFramework.UI
{
    /// <summary>
    /// Komponen grafis prosedural uGUI untuk menggambar sektor lingkaran (annular wedge) tajam beresolusi tinggi
    /// untuk CS:GO 2-tier Radial Buy Wheel. Zero pixelation pada 1366x768 hingga 3840x2160.
    /// Konvensi sudut: 0° = jam 12 (atas / +Y), bertambah searah jarum jam (clockwise).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class RadialWedgeGraphic : MaskableGraphic
    {
        [SerializeField, Range(0f, 0.98f)] private float innerRadiusRatio = 0.44f;
        [SerializeField, Range(0.02f, 1.0f)] private float outerRadiusRatio = 0.98f;
        [SerializeField] private float startAngleDeg = -45f;
        [SerializeField, Range(0f, 360f)] private float sweepAngleDeg = 90f;
        [SerializeField, Range(0f, 20f)] private float gapPixels = 5f;
        [SerializeField, Range(6, 128)] private int arcSegments = 48;
        [SerializeField, Range(0f, 2f)] private float edgeSoftnessPx = 1.15f;

        [Header("Optional Outer Accent Rim")]
        [SerializeField] private bool drawOuterAccent = false;
        [SerializeField, Range(1f, 16f)] private float accentThicknessPx = 4f;
        [SerializeField] private Color accentColor = new Color32(245, 166, 35, 255);

        public float InnerRadiusRatio
        {
            get => innerRadiusRatio;
            set { if (!Mathf.Approximately(innerRadiusRatio, value)) { innerRadiusRatio = Mathf.Clamp(value, 0f, 0.98f); SetVerticesDirty(); } }
        }

        public float OuterRadiusRatio
        {
            get => outerRadiusRatio;
            set { if (!Mathf.Approximately(outerRadiusRatio, value)) { outerRadiusRatio = Mathf.Clamp(value, 0.02f, 1f); SetVerticesDirty(); } }
        }

        public float StartAngleDeg
        {
            get => startAngleDeg;
            set { if (!Mathf.Approximately(startAngleDeg, value)) { startAngleDeg = value; SetVerticesDirty(); } }
        }

        public float SweepAngleDeg
        {
            get => sweepAngleDeg;
            set { if (!Mathf.Approximately(sweepAngleDeg, value)) { sweepAngleDeg = Mathf.Clamp(value, 0f, 360f); SetVerticesDirty(); } }
        }

        public float GapPixels
        {
            get => gapPixels;
            set { if (!Mathf.Approximately(gapPixels, value)) { gapPixels = Mathf.Max(0f, value); SetVerticesDirty(); } }
        }

        public bool DrawOuterAccent
        {
            get => drawOuterAccent;
            set { if (drawOuterAccent != value) { drawOuterAccent = value; SetVerticesDirty(); } }
        }

        public float AccentThicknessPx
        {
            get => accentThicknessPx;
            set { if (!Mathf.Approximately(accentThicknessPx, value)) { accentThicknessPx = Mathf.Max(0f, value); SetVerticesDirty(); } }
        }

        public Color AccentColor
        {
            get => accentColor;
            set { if (accentColor != value) { accentColor = value; SetVerticesDirty(); } }
        }

        public void Configure(float innerRatio, float outerRatio, float startDeg, float sweepDeg, float gapPx, int segments = 48)
        {
            innerRadiusRatio = Mathf.Clamp(innerRatio, 0f, 0.98f);
            outerRadiusRatio = Mathf.Clamp(outerRatio, 0.02f, 1f);
            startAngleDeg = startDeg;
            sweepAngleDeg = Mathf.Clamp(sweepDeg, 0f, 360f);
            gapPixels = Mathf.Max(0f, gapPx);
            arcSegments = Mathf.Clamp(segments, 6, 128);
            SetVerticesDirty();
        }

        public float GetMidAngleDeg() => startAngleDeg + sweepAngleDeg * 0.5f;

        /// <summary>
        /// Arah unit vektor tengah wedge (konvensi 0° = +Y / jam 12, clockwise).
        /// </summary>
        public Vector2 GetMidDirection()
        {
            float rad = GetMidAngleDeg() * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (sweepAngleDeg <= 0.1f) return;

            Rect r = rectTransform.rect;
            float maxRadius = Mathf.Min(r.width, r.height) * 0.5f;
            if (maxRadius <= 1f) return;

            Vector2 center = r.center;
            float rIn = maxRadius * Mathf.Clamp01(innerRadiusRatio);
            float rOut = maxRadius * Mathf.Clamp01(outerRadiusRatio);
            if (rOut <= rIn + 0.5f) return;

            bool isFullRing = sweepAngleDeg >= 359.95f;
            float halfGapInDeg = isFullRing || rIn < 1f ? 0f : (gapPixels * 0.5f / rIn) * Mathf.Rad2Deg;
            float halfGapOutDeg = isFullRing ? 0f : (gapPixels * 0.5f / rOut) * Mathf.Rad2Deg;

            // Pastikan celah tidak pernah membalik sudut wedge kecil
            float maxHalfGap = sweepAngleDeg * 0.42f;
            halfGapInDeg = Mathf.Min(halfGapInDeg, maxHalfGap);
            halfGapOutDeg = Mathf.Min(halfGapOutDeg, maxHalfGap);

            float inStart = startAngleDeg + halfGapInDeg;
            float inEnd = startAngleDeg + sweepAngleDeg - halfGapInDeg;
            float outStart = startAngleDeg + halfGapOutDeg;
            float outEnd = startAngleDeg + sweepAngleDeg - halfGapOutDeg;

            Color32 bodyColor = color;
            Color32 bodyFade = new Color32(bodyColor.r, bodyColor.g, bodyColor.b, 0);

            int segs = Mathf.Clamp(arcSegments, 6, 128);
            float aa = Mathf.Min(edgeSoftnessPx, (rOut - rIn) * 0.2f);

            // Body annulus sector with soft inner & outer anti-aliasing feather
            if (aa > 0.1f)
            {
                AddArcStrip(vh, center, rIn, rIn + aa, inStart, inEnd, outStart, outEnd, 0f, 1f, segs, bodyFade, bodyColor, false);
                AddArcStrip(vh, center, rIn + aa, rOut - aa, inStart, inEnd, outStart, outEnd, 0f, 1f, segs, bodyColor, bodyColor, false);
                AddArcStrip(vh, center, rOut - aa, rOut, inStart, inEnd, outStart, outEnd, 0f, 1f, segs, bodyColor, bodyFade, false);
            }
            else
            {
                AddArcStrip(vh, center, rIn, rOut, inStart, inEnd, outStart, outEnd, 0f, 1f, segs, bodyColor, bodyColor, false);
            }

            // Optional outer accent arc (dipakai untuk highlight hover/selected atau outer ring timer)
            if (drawOuterAccent && accentThicknessPx > 0.2f && accentColor.a > 0.004f)
            {
                Color32 rimCol = accentColor;
                float rimOut = rOut;
                float rimIn = Mathf.Max(rIn, rOut - accentThicknessPx);
                AddArcStrip(vh, center, rimIn, rimOut, outStart, outEnd, outStart, outEnd, 0f, 1f, segs, rimCol, rimCol, true);
            }
        }

        private static void AddArcStrip(
            VertexHelper vh,
            Vector2 center,
            float rInner,
            float rOuter,
            float inStartDeg,
            float inEndDeg,
            float outStartDeg,
            float outEndDeg,
            float tMin,
            float tMax,
            int segments,
            Color32 colInner,
            Color32 colOuter,
            bool useOuterAnglesForBoth)
        {
            int baseIndex = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;

            for (int i = 0; i <= segments; i++)
            {
                float t = Mathf.Lerp(tMin, tMax, (float)i / segments);
                float degOut = Mathf.Lerp(outStartDeg, outEndDeg, t);
                float degIn = useOuterAnglesForBoth ? degOut : Mathf.Lerp(inStartDeg, inEndDeg, t);

                float radOut = degOut * Mathf.Deg2Rad;
                float radIn = degIn * Mathf.Deg2Rad;

                Vector2 dirOut = new Vector2(Mathf.Sin(radOut), Mathf.Cos(radOut));
                Vector2 dirIn = new Vector2(Mathf.Sin(radIn), Mathf.Cos(radIn));

                v.position = center + dirIn * rInner;
                v.color = colInner;
                v.uv0 = new Vector2(t, 0f);
                vh.AddVert(v);

                v.position = center + dirOut * rOuter;
                v.color = colOuter;
                v.uv0 = new Vector2(t, 1f);
                vh.AddVert(v);
            }

            for (int i = 0; i < segments; i++)
            {
                int idx = baseIndex + i * 2;
                vh.AddTriangle(idx, idx + 1, idx + 3);
                vh.AddTriangle(idx, idx + 3, idx + 2);
            }
        }
    }
}
