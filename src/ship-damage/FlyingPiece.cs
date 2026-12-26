using UnityEngine;

namespace ShipDamage;

/// <summary>
/// A copy of a lost weapon mount that is thrown overboard, splashes and sinks. It shares the mount's model and paint and
/// follows a simple arc without collisions, so it costs next to nothing.
/// </summary>
internal sealed class FlyingPiece : MonoBehaviour
{
    /// <summary>Nobody can see a gun fly from further away than this, in metres.</summary>
    private const float VisibleRange = 6000f;

    private const float Gravity = 9.81f;
    private const float SinkingSpeed = 2.5f;
    private const float SecondsSinking = 8f;
    private const float LongestFlight = 20f;

    private static int flying;

    private Vector3 velocity, spinAxis;
    private float spin, age;
    private bool inWater;

    internal static void Launch(Unit ship, UnitPart section, Transform mount, MeshRenderer[] renderers, Bounds bounds)
    {
        if (flying >= Settings.MostFlyingPieces || bounds.center.y <= Datum.LocalSeaY || !Near(bounds.center)) return;

        var piece = new GameObject("Blown off " + mount.name).AddComponent<FlyingPiece>();
        // Everything that has to stay in place when the game moves the world is a child of the origin.
        piece.transform.SetParent(Datum.origin, false);
        piece.transform.position = bounds.center;
        foreach (MeshRenderer renderer in renderers) Copy(renderer, piece.transform);

        Transform hull = ship.transform;
        float side = Vector3.Dot(bounds.center - hull.position, hull.right);
        float direction = Mathf.Abs(side) < 1f ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(side);
        float size = bounds.size.magnitude;
        float up = UpwardSpeed(size) * Random.Range(0.85f, 1.2f);
        float clear = ship.definition.width * 0.5f - Mathf.Abs(side) + size;
        float outward = OutwardSpeed(clear * Random.Range(1f, 1.4f), up, bounds.center.y - Datum.LocalSeaY);
        piece.velocity = Vector3.up * up + hull.right * (direction * outward) + hull.forward * Random.Range(-3f, 3f);
        if (section.rb != null) piece.velocity += section.rb.GetPointVelocity(bounds.center);
        piece.spinAxis = Random.onUnitSphere;
        piece.spin = Random.Range(200f, 500f) / Mathf.Max(2f, size);
    }

    /// <summary>Small mounts go up about 11 m, and big gun turrets about 3 m.</summary>
    internal static float UpwardSpeed(float size) => Mathf.Lerp(15f, 8f, Mathf.InverseLerp(3f, 20f, size));

    /// <summary>The sideways speed that brings a piece <paramref name="distance"/> away by the time it reaches the water.</summary>
    internal static float OutwardSpeed(float distance, float up, float height)
    {
        float seconds = (up + Mathf.Sqrt(up * up + 2f * Gravity * Mathf.Max(0f, height))) / Gravity;
        return Mathf.Clamp(distance / seconds, 3f, 25f);
    }

    private static bool Near(Vector3 place)
    {
        CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
        return camera == null || (camera.transform.position - place).sqrMagnitude < VisibleRange * VisibleRange;
    }

    private static void Copy(MeshRenderer renderer, Transform piece)
    {
        if (!renderer.TryGetComponent(out MeshFilter filter)) return;
        var copy = new GameObject(renderer.name) { layer = renderer.gameObject.layer };
        copy.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
        copy.transform.localScale = renderer.transform.lossyScale;
        copy.transform.SetParent(piece, true);
        copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
        MeshRenderer model = copy.AddComponent<MeshRenderer>();
        model.sharedMaterials = renderer.sharedMaterials;
        model.shadowCastingMode = renderer.shadowCastingMode;
    }

    private void OnEnable() => flying++;

    private void OnDisable() => flying--;

    private void Update()
    {
        float seconds = Time.deltaTime;
        age += seconds;
        if (age > LongestFlight) Destroy(gameObject);
        if (inWater)
        {
            velocity = Vector3.MoveTowards(velocity, Vector3.down * SinkingSpeed, 30f * seconds);
            spin = Mathf.MoveTowards(spin, 5f, 200f * seconds);
        }
        else
        {
            velocity += Vector3.down * (Gravity * seconds);
            if (transform.position.y <= Datum.LocalSeaY) HitWater();
        }
        transform.position += velocity * seconds;
        transform.Rotate(spinAxis, spin * seconds, Space.World);
    }

    private void HitWater()
    {
        inWater = true;
        Destroy(gameObject, SecondsSinking);
        if (SceneSingleton<ParticleEffectManager>.i == null || GameAssets.i == null) return;
        var surface = new Vector3(transform.position.x, Datum.LocalSeaY, transform.position.z);
        SceneSingleton<ParticleEffectManager>.i.GetPrefabEffect(GameAssets.i.splash_large).Play(surface, Quaternion.LookRotation(Vector3.up));
    }
}
