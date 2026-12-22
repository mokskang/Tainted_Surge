using UnityEngine;

/// What marks a laid mine of a Lv 5 branch: a thin line of light standing
/// straight up out of its middle, and ripples spreading slowly outwards
/// over the ground round it - both in the branch's colour (Nuclear Blast
/// red, Modified Mine yellow, Purifying Mine green). It is its own object
/// beside the mine (mine models are scaled and turned every which way)
/// and goes when the mine does.
public class MineBeacon : MonoBehaviour
{
    private const int RingPoints = 48;

    private GameObject mine;
    private Color color;
    private float reach, rippleSeconds, lineWidth;
    private LineRenderer beam;
    private LineRenderer[] rings;
    private float age;

    public static MineBeacon Create(GameObject mine, Vector3 ground, Color color, float beamHeight, float beamWidth,
                                    float rippleReach, int ripples, float rippleSeconds, float rippleWidth)
    {
        var go = new GameObject("MineBeacon");
        go.transform.position = ground;
        var beacon = go.AddComponent<MineBeacon>();
        beacon.mine = mine;
        beacon.color = color;
        beacon.reach = rippleReach;
        beacon.rippleSeconds = Mathf.Max(0.2f, rippleSeconds);
        beacon.lineWidth = rippleWidth;

        // The line: brightest at the mine, fading out towards the top.
        if (beamHeight > 0f && beamWidth > 0f)
        {
            beacon.beam = beacon.Line("Beam", false);
            beacon.beam.positionCount = 2;
            beacon.beam.SetPosition(0, ground + Vector3.up * 0.05f);
            beacon.beam.SetPosition(1, ground + Vector3.up * beamHeight);
            beacon.beam.alignment = LineAlignment.View;
            beacon.beam.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
            beacon.beam.widthMultiplier = beamWidth;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            beacon.beam.colorGradient = fade;
        }

        // The ripples: circles lying on the ground, each a step behind the last.
        beacon.rings = new LineRenderer[Mathf.Max(0, ripples)];
        for (int i = 0; i < beacon.rings.Length; i++)
        {
            LineRenderer ring = beacon.Line("Ripple", true);
            ring.positionCount = RingPoints;
            ring.transform.position = ground + Vector3.up * 0.07f;
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);    // flat on the ground
            ring.alignment = LineAlignment.TransformZ;
            beacon.rings[i] = ring;
        }
        beacon.Draw();
        return beacon;
    }

    private LineRenderer Line(string name, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = !loop;
        line.loop = loop;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = Resources.Load<Material>("ShardTrail");
        return line;
    }

    private void Update()
    {
        if (mine == null) { Destroy(gameObject); return; }
        age += Time.deltaTime;
        Draw();
    }

    private void Draw()
    {
        // Appears over a moment, then breathes gently.
        float shown = Mathf.Clamp01(age / 0.35f);
        if (beam != null)
            beam.material.SetColor("_Color", color * shown * (0.8f + 0.2f * Mathf.Sin(age * 3.2f)));

        for (int i = 0; i < rings.Length; i++)
        {
            // 0 at the mine, 1 at full reach; thin and gone by the time it gets there.
            float u = Mathf.Repeat(age / rippleSeconds + (float)i / rings.Length, 1f);
            float radius = Mathf.Lerp(0.15f, 1f, u) * reach;
            LineRenderer ring = rings[i];
            for (int p = 0; p < RingPoints; p++)
            {
                float a = p * Mathf.PI * 2f / RingPoints;
                ring.SetPosition(p, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            ring.widthMultiplier = lineWidth * (1f - 0.5f * u);
            float fade = Mathf.Sin(Mathf.Clamp01(u * 5f) * Mathf.PI * 0.5f) * (1f - u);   // in quickly, out slowly
            ring.material.SetColor("_Color", color * shown * fade);
        }
    }

    private void OnDestroy()
    {
        if (beam != null && beam.material != null) Destroy(beam.material);
        if (rings != null)
            foreach (LineRenderer ring in rings)
                if (ring != null && ring.material != null) Destroy(ring.material);
    }
}
