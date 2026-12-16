using UnityEngine;

/// <summary>
/// 敵人死掉時噴出的小碎片（組員 E）。
/// 全場共用一個粒子系統，同時死很多隻也不會卡。
/// </summary>
public static class DeathBurst
{
    private static ParticleSystem particles;

    public static void Spawn(Vector3 position, Color color, int count = 12, float size = 1f)
    {
        if (!Application.isPlaying) return;
        if (particles == null) particles = Create();

        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            emit.position = new Vector3(position.x, position.y, 0f) + (Vector3)(dir * 0.2f * size);
            emit.velocity = dir * Random.Range(1.5f, 5f) * size;
            emit.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.35f));
            emit.startSize = Random.Range(0.08f, 0.22f) * size;
            emit.startLifetime = Random.Range(0.25f, 0.55f);
            particles.Emit(emit, 1);
        }
    }

    private static ParticleSystem Create()
    {
        GameObject go = new GameObject("DeathBurst (auto)");
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop();
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 500;
        main.gravityModifier = 0f;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var limit = ps.limitVelocityOverLifetime;   // 越飛越慢
        limit.enabled = true;
        limit.limit = 0.5f;
        limit.dampen = 0.15f;
        var fade = ps.sizeOverLifetime;             // 越來越小
        fade.enabled = true;
        fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default"));
        r.sortingOrder = 55;
        ps.Play();
        return ps;
    }
}
