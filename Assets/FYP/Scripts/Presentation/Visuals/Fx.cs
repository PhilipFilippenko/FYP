// AI assistance:
//   This script was generated with Claude Code, an AI coding assistant:
//   Anthropic (2026) Claude Code [Large language model].
//   Available at: https://claude.com/claude-code (Accessed: 28 November 2026).

using System.Collections.Generic;
using UnityEngine;

namespace FYP
{
    public enum FxTex { Smoke, Dot, Shard, Ring, Splat, Flare }

    public static class FxKit
    {
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<FxTex, Texture2D> textures = new Dictionary<FxTex, Texture2D>();

        public static bool IsSheet(FxTex tex)
        {
            return tex == FxTex.Smoke || tex == FxTex.Shard || tex == FxTex.Splat;
        }

        public static Material Get(FxTex tex, bool additive)
        {
            string key = tex + (additive ? "+" : "");
            Material material;
            if (materials.TryGetValue(key, out material) && material != null)
                return material;
            material = new Material(MagicFx.material);
            material.SetTexture("_BaseMap", Texture(tex));
            if (additive)
            {
                material.SetFloat("_Blend", 2);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            }
            materials[key] = material;
            return material;
        }

        public static Texture2D Texture(FxTex tex)
        {
            Texture2D texture;
            if (textures.TryGetValue(tex, out texture) && texture != null)
                return texture;
            switch (tex)
            {
                case FxTex.Smoke: texture = Sheet(64, SmokeTile); break;
                case FxTex.Shard: texture = Sheet(32, ShardTile); break;
                case FxTex.Splat: texture = Sheet(64, SplatTile); break;
                case FxTex.Ring: texture = Single(128, RingPixel); break;
                case FxTex.Flare: texture = Single(64, FlarePixel); break;
                default: texture = Single(32, DotPixel); break;
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            textures[tex] = texture;
            return texture;
        }

        delegate float Pixel(float x, float y);
        delegate float Tile(float x, float y, int variant);

        static Texture2D Single(int size, Pixel pixel)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] colors = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = Mathf.Clamp01(pixel((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1));
                    colors[y * size + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(colors);
            t.Apply();
            return t;
        }

        static Texture2D Sheet(int tile, Tile pixel)
        {
            int size = tile * 2;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] colors = new Color[size * size];
            for (int ty = 0; ty < 2; ty++)
                for (int tx = 0; tx < 2; tx++)
                {
                    int variant = (1 - ty) * 2 + tx;
                    for (int y = 0; y < tile; y++)
                        for (int x = 0; x < tile; x++)
                        {
                            float a = 0;
                            for (int sy = 0; sy < 2; sy++)
                                for (int sx = 0; sx < 2; sx++)
                                    a += pixel((x + 0.25f + sx * 0.5f) / tile * 2 - 1, (y + 0.25f + sy * 0.5f) / tile * 2 - 1, variant);
                            a = Mathf.Clamp01(a / 4);
                            float shade = 0.82f + 0.18f * Fbm(x * 0.15f + variant * 7, y * 0.15f, variant);
                            colors[(ty * tile + y) * size + tx * tile + x] = new Color(shade, shade, shade, a);
                        }
                }
            t.SetPixels(colors);
            t.Apply();
            return t;
        }

        static float Hash(int x, int y, int seed)
        {
            int h = x * 374761393 + y * 668265263 + seed * 982451653;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        static float Noise(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx);
            float b = Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Fbm(float x, float y, int seed)
        {
            float sum = 0, amp = 0.5f;
            for (int i = 0; i < 4; i++)
            {
                sum += Noise(x, y, seed + i * 31) * amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }
            return sum / 0.9375f;
        }

        static float SmokeTile(float x, float y, int v)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float n = Fbm(x * 2.2f + v * 13.1f, y * 2.2f - v * 5.3f, 11 + v);
            float a = (1 - r) * 1.7f - 0.45f + (n - 0.5f) * 1.3f;
            return Mathf.SmoothStep(0, 1, a) * 0.85f;
        }

        static float ShardTile(float x, float y, int v)
        {
            int corners = 4 + v % 3;
            float angle = Mathf.Atan2(y, x);
            float r = Mathf.Sqrt(x * x + y * y);
            float step = Mathf.PI * 2 / corners;
            float rotation = Hash(v, 3, 7) * step;
            int k = Mathf.FloorToInt(Mathf.Repeat(angle - rotation, Mathf.PI * 2) / step);
            float a0 = rotation + k * step, a1 = a0 + step;
            float r0 = 0.45f + 0.5f * Hash(v, k % corners, 9);
            float r1 = 0.45f + 0.5f * Hash(v, (k + 1) % corners, 9);
            Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r0;
            Vector2 p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r1;
            Vector2 edge = p1 - p0;
            float side = edge.x * (y - p0.y) - edge.y * (x - p0.x);
            return side >= 0 && r < 1 ? 1 : 0;
        }

        static float SplatTile(float x, float y, int v)
        {
            float angle = Mathf.Atan2(y, x);
            float r = Mathf.Sqrt(x * x + y * y);
            float edge = 0.38f + 0.22f * Fbm(Mathf.Cos(angle) * 1.6f + v * 4, Mathf.Sin(angle) * 1.6f, 21 + v);
            if (r < edge)
                return 1;
            for (int i = 0; i < 7; i++)
            {
                float da = Hash(v, i, 31) * Mathf.PI * 2;
                float dr = 0.55f + 0.35f * Hash(v, i, 37);
                float size = 0.03f + 0.06f * Hash(v, i, 41);
                float dx = x - Mathf.Cos(da) * dr, dy = y - Mathf.Sin(da) * dr;
                if (dx * dx + dy * dy < size * size)
                    return 1;
            }
            return 0;
        }

        static float RingPixel(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float band = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.06f, 2));
            float inner = Mathf.SmoothStep(0.35f, 0.86f, r) * (r < 0.88f ? 0.22f : 0);
            float breakup = 0.55f + 0.45f * Fbm(Mathf.Cos(angle) * 3 + 10, Mathf.Sin(angle) * 3, 5);
            return (band + inner) * breakup;
        }

        static float FlarePixel(float x, float y)
        {
            float r2 = x * x + y * y;
            float core = Mathf.Exp(-r2 * 28);
            float glow = Mathf.Exp(-r2 * 5) * 0.35f;
            float streaks = Mathf.Exp(-Mathf.Abs(y) * 45) * Mathf.Exp(-x * x * 2.5f) + Mathf.Exp(-Mathf.Abs(x) * 45) * Mathf.Exp(-y * y * 6) * 0.5f;
            return core + glow + streaks * 0.8f;
        }

        static float DotPixel(float x, float y)
        {
            float r2 = x * x + y * y;
            return Mathf.Exp(-r2 * 4.5f) * 1.1f;
        }

        public static ParticleSystem Make(string name, Vector3 position, Transform parent, float duration, bool loop, bool local,
            ParticleSystem.MinMaxGradient colors, FxTex tex, bool additive)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            if (parent != null)
                go.transform.SetParent(parent, true);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = duration;
            main.loop = loop;
            main.startColor = colors;
            main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.maxParticles = 400;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);

            var emission = ps.emission;
            emission.rateOverTime = 0;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;

            Fade(ps, 0.6f);

            if (IsSheet(tex))
            {
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 2;
                sheet.numTilesY = 2;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0, 0.999f);
                sheet.cycleCount = 1;
            }

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = Get(tex, additive);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 10;
            return ps;
        }

        public static void Fade(ParticleSystem ps, float holdUntil)
        {
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, holdUntil), new GradientAlphaKey(0, 1) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
        }

        public static void FadeInOut(ParticleSystem ps, float inUntil, float outFrom)
        {
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, inUntil), new GradientAlphaKey(1, outFrom), new GradientAlphaKey(0, 1) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
        }

        public static void Grow(ParticleSystem ps, float from, float to)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve curve = new AnimationCurve(new Keyframe(0, from, 0, (to - from) * 2.2f), new Keyframe(1, to, 0, 0));
            size.size = new ParticleSystem.MinMaxCurve(1, curve);
        }

        public static void Spin(ParticleSystem ps, float degreesPerSecond)
        {
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-degreesPerSecond * Mathf.Deg2Rad, degreesPerSecond * Mathf.Deg2Rad);
        }

        public static void Stretch(ParticleSystem ps, float velocityScale, float lengthScale)
        {
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = lengthScale;
        }

        public static void Flat(ParticleSystem ps)
        {
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        public static void Burst(ParticleSystem ps, float count)
        {
            var emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)Mathf.Max(1, count)) });
        }

        public static void Drag(ParticleSystem ps, float dampen)
        {
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0;
            limit.dampen = dampen;
        }

        static Mesh rockMesh;

        public static GameObject Rock()
        {
            if (rockMesh == null)
                rockMesh = BuildRock();
            GameObject rock = new GameObject("BossRock");
            rock.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            rock.AddComponent<MeshRenderer>();
            return rock;
        }

        static Mesh BuildRock()
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            List<Vector3> v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            Dictionary<long, int> mids = new Dictionary<long, int>();
            List<int> faces = new List<int>();
            for (int i = 0; i < f.Length; i += 3)
            {
                int a = Mid(v, mids, f[i], f[i + 1]), b = Mid(v, mids, f[i + 1], f[i + 2]), c = Mid(v, mids, f[i + 2], f[i]);
                faces.AddRange(new[] { f[i], a, c, f[i + 1], b, a, f[i + 2], c, b, a, b, c });
            }
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 n = v[i].normalized;
                float bump = 0.72f + 0.42f * Fbm(n.x * 1.7f + 3, n.y * 1.7f + n.z * 1.3f, 77);
                v[i] = n * bump * 0.5f;
            }
            Vector3[] vertices = new Vector3[faces.Count];
            int[] triangles = new int[faces.Count];
            for (int i = 0; i < faces.Count; i++)
            {
                vertices[i] = v[faces[i]];
                triangles[i] = i;
            }
            Mesh mesh = new Mesh();
            mesh.name = "Rock";
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static int Mid(List<Vector3> v, Dictionary<long, int> mids, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            int index;
            if (mids.TryGetValue(key, out index))
                return index;
            v.Add((v[a] + v[b]) * 0.5f);
            mids[key] = v.Count - 1;
            return v.Count - 1;
        }

        public static ParticleSystem.MinMaxGradient Between(Color a, Color b)
        {
            return new ParticleSystem.MinMaxGradient(a, b);
        }
    }

    public static class CombatFx
    {
        static Material trailMaterial;

        static Material TrailMaterial()
        {
            if (trailMaterial != null)
                return trailMaterial;
            const int length = 64, width = 32;
            Texture2D band = new Texture2D(length, width, TextureFormat.RGBA32, false);
            for (int y = 0; y < width; y++)
            {
                float v = (y + 0.5f) / width;
                float across = Mathf.Pow(Mathf.Sin(Mathf.PI * v), 1.5f);
                for (int x = 0; x < length; x++)
                {
                    float streak = 0.55f + 0.45f * Mathf.PerlinNoise(x * 0.05f, y * 0.55f);
                    float edge = v > 0.75f ? 1.25f : 1f;
                    band.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(across * streak * edge)));
                }
            }
            band.wrapMode = TextureWrapMode.Clamp;
            band.Apply();
            trailMaterial = new Material(FxKit.Get(FxTex.Dot, true));
            trailMaterial.SetTexture("_BaseMap", band);
            return trailMaterial;
        }

        public static void Blood(Vector3 point, Vector3 towardAttacker, float damage)
        {
            float power = Mathf.Clamp01(damage / 40f);
            Quaternion outward = Quaternion.LookRotation(Vector3.Lerp(towardAttacker, Vector3.up, 0.35f));

            ParticleSystem flash = FxKit.Make("HitFlash", point + towardAttacker * 0.15f, null, 0.2f, false, false,
                new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.75f, 0.85f)), FxTex.Flare, true);
            var main = flash.main;
            main.startLifetime = 0.09f;
            main.startSize = 1.1f + power;
            main.startSpeed = 0;
            FxKit.Grow(flash, 1, 0.5f);
            FxKit.Burst(flash, 1);
            flash.Play();

            ParticleSystem spray = FxKit.Make("BloodSpray", point, null, 1f, false, false,
                FxKit.Between(new Color(0.32f, 0.01f, 0.01f), new Color(0.62f, 0.05f, 0.03f)), FxTex.Dot, false);
            spray.transform.rotation = outward;
            main = spray.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.gravityModifier = 2.5f;
            var shape = spray.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32;
            shape.radius = 0.06f;
            FxKit.Stretch(spray, 0.025f, 1.6f);
            FxKit.Fade(spray, 0.8f);
            FxKit.Burst(spray, 14 + power * 30);
            spray.Play();

            ParticleSystem chunks = FxKit.Make("BloodChunks", point, null, 1.2f, false, false,
                FxKit.Between(new Color(0.22f, 0.01f, 0.01f), new Color(0.4f, 0.03f, 0.02f)), FxTex.Splat, false);
            chunks.transform.rotation = outward;
            main = chunks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
            main.gravityModifier = 3f;
            shape = chunks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40;
            shape.radius = 0.05f;
            FxKit.Spin(chunks, 500);
            FxKit.Fade(chunks, 0.85f);
            FxKit.Burst(chunks, 3 + power * 7);
            chunks.Play();

            ParticleSystem mist = FxKit.Make("BloodMist", point + towardAttacker * 0.1f, null, 0.8f, false, false,
                FxKit.Between(new Color(0.3f, 0.02f, 0.02f, 0.45f), new Color(0.5f, 0.04f, 0.03f, 0.35f)), FxTex.Smoke, false);
            mist.transform.rotation = outward;
            main = mist.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            shape = mist.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 45;
            shape.radius = 0.1f;
            FxKit.Grow(mist, 1, 2.2f);
            FxKit.Spin(mist, 60);
            FxKit.Fade(mist, 0.2f);
            FxKit.Burst(mist, 3 + power * 4);
            mist.Play();

            RaycastHit hit;
            if (!Physics.Raycast(point + towardAttacker * 0.4f + Vector3.up * 0.2f, Vector3.down, out hit, 10f, ~0, QueryTriggerInteraction.Ignore))
                return;
            ParticleSystem splats = FxKit.Make("BloodSplat", hit.point + Vector3.up * 0.02f + towardAttacker * 0.6f, null, 8f, false, false,
                FxKit.Between(new Color(0.16f, 0.005f, 0.005f, 0.92f), new Color(0.3f, 0.02f, 0.015f, 0.92f)), FxTex.Splat, false);
            main = splats.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
            main.startSpeed = 0;
            shape = splats.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.6f;
            shape.rotation = new Vector3(90, 0, 0);
            FxKit.Flat(splats);
            FxKit.FadeInOut(splats, 0.02f, 0.75f);
            FxKit.Burst(splats, 2 + power * 4);
            splats.Play();
        }

        public static void Dust(Vector3 floor, float radius)
        {
            ParticleSystem.MinMaxGradient stone = FxKit.Between(new Color(0.3f, 0.27f, 0.23f), new Color(0.58f, 0.52f, 0.44f));

            ParticleSystem debris = FxKit.Make("ImpactDebris", floor + Vector3.up * 0.15f, null, 1.4f, false, false, stone, FxTex.Shard, false);
            debris.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var main = debris.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.2f, radius * 2.8f);
            main.gravityModifier = 2.6f;
            var shape = debris.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55;
            shape.radius = radius * 0.25f;
            FxKit.Spin(debris, 700);
            FxKit.Fade(debris, 0.8f);
            FxKit.Burst(debris, 18 + radius * 6);
            debris.Play();

            ParticleSystem cloud = FxKit.Make("ImpactCloud", floor + Vector3.up * 0.35f, null, 2.4f, false, false,
                FxKit.Between(new Color(0.62f, 0.56f, 0.47f, 0.9f), new Color(0.78f, 0.72f, 0.62f, 0.75f)), FxTex.Smoke, false);
            main = cloud.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.5f, radius * 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.4f, radius * 1.3f);
            shape = cloud.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.3f;
            shape.rotation = new Vector3(90, 0, 0);
            FxKit.Grow(cloud, 0.6f, 1.8f);
            FxKit.Spin(cloud, 40);
            FxKit.Drag(cloud, 0.06f);
            FxKit.FadeInOut(cloud, 0.08f, 0.35f);
            FxKit.Burst(cloud, 12 + radius * 2);
            cloud.Play();

            ParticleSystem ring = FxKit.Make("ImpactRing", floor + Vector3.up * 0.05f, null, 0.6f, false, false,
                new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.7f, 0.6f, 0.8f)), FxTex.Ring, false);
            main = ring.main;
            main.startLifetime = 0.45f;
            main.startSize = radius * 2.8f;
            main.startSpeed = 0;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            shape = ring.shape;
            shape.radius = 0.01f;
            FxKit.Flat(ring);
            FxKit.Grow(ring, 0.25f, 1f);
            FxKit.Fade(ring, 0.2f);
            FxKit.Burst(ring, 1);
            ring.Play();
        }

        public static void Rubble(Vector3 point, float size)
        {
            ParticleSystem rubble = FxKit.Make("RockRubble", point + Vector3.up * 0.3f, null, 1.6f, false, false,
                FxKit.Between(new Color(0.2f, 0.18f, 0.16f), new Color(0.38f, 0.34f, 0.29f)), FxTex.Shard, false);
            rubble.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var main = rubble.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.18f, size * 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.gravityModifier = 3f;
            var shape = rubble.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 50;
            shape.radius = size * 0.3f;
            FxKit.Spin(rubble, 500);
            FxKit.Fade(rubble, 0.85f);
            FxKit.Burst(rubble, 10);
            rubble.Play();
        }

        public static void AirRing(Vector3 center, float fromRadius, float toRadius, float time)
        {
            ParticleSystem ring = FxKit.Make("AirRing", center + Vector3.up * 0.3f, null, time + 0.2f, false, false,
                new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.92f, 0.95f, 0.45f)), FxTex.Ring, false);
            var main = ring.main;
            main.startLifetime = time;
            main.startSize = toRadius * 2.2f;
            main.startSpeed = 0;
            var shape = ring.shape;
            shape.radius = 0.01f;
            FxKit.Flat(ring);
            FxKit.Grow(ring, Mathf.Max(0.05f, fromRadius / toRadius), 1f);
            FxKit.Fade(ring, 0.35f);
            FxKit.Burst(ring, 1);
            ring.Play();

            ParticleSystem puffs = FxKit.Make("AirPuffs", center + Vector3.up * 0.4f, null, time + 0.6f, false, false,
                FxKit.Between(new Color(0.8f, 0.78f, 0.75f, 0.3f), new Color(0.6f, 0.57f, 0.52f, 0.22f)), FxTex.Smoke, false);
            main = puffs.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(time * 0.9f, time * 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = (toRadius - fromRadius) / time;
            shape = puffs.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(fromRadius, 0.3f);
            shape.radiusThickness = 0;
            shape.rotation = new Vector3(90, 0, 0);
            FxKit.Grow(puffs, 0.7f, 1.6f);
            FxKit.Spin(puffs, 50);
            FxKit.Drag(puffs, 0.02f);
            FxKit.FadeInOut(puffs, 0.1f, 0.4f);
            FxKit.Burst(puffs, Mathf.Clamp(toRadius * 2.5f, 12, 48));
            puffs.Play();
        }

        public static TrailRenderer Trail(Transform at, float width, float time, bool flat)
        {
            Vector3 s = at.lossyScale;
            at.localScale = new Vector3(at.localScale.x / s.x, at.localScale.y / s.y, at.localScale.z / s.z);
            TrailRenderer trail = at.gameObject.AddComponent<TrailRenderer>();
            trail.alignment = flat ? LineAlignment.TransformZ : LineAlignment.View;
            trail.widthMultiplier = width;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.35f, 0.75f), new Keyframe(1, 0.15f));
            trail.time = time;
            trail.minVertexDistance = 0.03f;
            trail.numCornerVertices = 2;
            trail.emitting = false;
            trail.material = TrailMaterial();
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(0.75f, 0.8f, 0.88f), 1) },
                         new[] { new GradientAlphaKey(0.75f, 0), new GradientAlphaKey(0.3f, 0.35f), new GradientAlphaKey(0, 1) });
            trail.colorGradient = fade;
            return trail;
        }
    }

    public static class MagicFx
    {
        public static Material material;
        public const float WhiteShare = 0.1f;

        static readonly Color Ink = new Color(0.02f, 0.02f, 0.025f, 0.9f);
        static readonly Color InkGrey = new Color(0.12f, 0.11f, 0.13f, 0.75f);

        public static ParticleSystem.MinMaxGradient Colors()
        {
            Gradient g = new Gradient();
            g.mode = GradientMode.Fixed;
            g.SetKeys(new[] { new GradientColorKey(Color.black, 1 - WhiteShare), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            ParticleSystem.MinMaxGradient colors = new ParticleSystem.MinMaxGradient(g);
            colors.mode = ParticleSystemGradientMode.RandomColor;
            return colors;
        }

        static ParticleSystem.MinMaxGradient White(float alpha)
        {
            return new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, alpha));
        }

        public static ParticleSystem Core(Transform ball)
        {
            ParticleSystem smoke = FxKit.Make("MagicCore", ball.position, ball, 1, true, true, FxKit.Between(Ink, InkGrey), FxTex.Smoke, false);
            var main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = 0;
            var shape = smoke.shape;
            shape.radius = 0.15f;
            var emission = smoke.emission;
            emission.rateOverTime = 50;
            Orbit(smoke, 1);
            FxKit.Grow(smoke, 0.6f, 1f);
            FxKit.Spin(smoke, 320);
            FxKit.FadeInOut(smoke, 0.2f, 0.6f);
            smoke.Play();

            ParticleSystem sparks = FxKit.Make("MagicCoreSparks", ball.position, smoke.transform, 1, true, true, White(0.9f), FxTex.Dot, true);
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startSpeed = 0;
            shape = sparks.shape;
            shape.radius = 0.25f;
            emission = sparks.emission;
            emission.rateOverTime = 35;
            Orbit(sparks, 1.5f);
            FxKit.Stretch(sparks, 0.05f, 1);
            sparks.Play();
            return smoke;
        }

        static void Orbit(ParticleSystem ps, float speed)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0;
            velocity.y = 0;
            velocity.z = 0;
            velocity.orbitalX = 5 * speed;
            velocity.orbitalY = 8 * speed;
            velocity.orbitalZ = 4 * speed;
            velocity.radial = -0.6f;
        }

        public static ParticleSystem Trail(Transform ball)
        {
            ParticleSystem smoke = FxKit.Make("MagicTrail", ball.position, ball, 1, true, false, FxKit.Between(Ink, InkGrey), FxTex.Smoke, false);
            var main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startColor = FxKit.Between(new Color(0.02f, 0.02f, 0.025f, 0.55f), new Color(0.12f, 0.11f, 0.13f, 0.4f));
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            var shape = smoke.shape;
            shape.radius = 0.12f;
            var emission = smoke.emission;
            emission.rateOverTime = 30;
            emission.rateOverDistance = 28;
            var noise = smoke.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 1.5f;
            FxKit.Grow(smoke, 1, 2.3f);
            FxKit.Spin(smoke, 120);
            FxKit.Fade(smoke, 0.3f);
            smoke.Play();

            ParticleSystem embers = FxKit.Make("MagicEmbers", ball.position, smoke.transform, 1, true, false, White(0.95f), FxTex.Dot, true);
            main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            shape = embers.shape;
            shape.radius = 0.15f;
            emission = embers.emission;
            emission.rateOverDistance = 5;
            noise = embers.noise;
            noise.enabled = true;
            noise.strength = 1.2f;
            noise.frequency = 2.5f;
            embers.Play();
            return smoke;
        }

        public static void Burst(Vector3 position, int count, float speed, float size)
        {
            ParticleSystem flash = FxKit.Make("MagicFlash", position, null, 0.2f, false, false, White(0.8f), FxTex.Flare, true);
            var main = flash.main;
            main.startLifetime = 0.08f;
            main.startSize = size * 4;
            main.startSpeed = 0;
            FxKit.Grow(flash, 1, 0.6f);
            FxKit.Burst(flash, 1);
            flash.Play();

            ParticleSystem cloud = FxKit.Make("MagicBurstSmoke", position, null, 1.2f, false, false, FxKit.Between(Ink, InkGrey), FxTex.Smoke, false);
            main = cloud.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 1.2f, size * 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.15f, speed * 0.45f);
            var shape = cloud.shape;
            shape.radius = 0.2f;
            FxKit.Grow(cloud, 0.5f, 1.8f);
            FxKit.Spin(cloud, 90);
            FxKit.Drag(cloud, 0.08f);
            FxKit.FadeInOut(cloud, 0.05f, 0.4f);
            FxKit.Burst(cloud, Mathf.Max(8, count / 8f));
            cloud.Play();

            ParticleSystem shards = FxKit.Make("MagicShards", position, null, 1.2f, false, false, FxKit.Between(Ink, InkGrey), FxTex.Shard, false);
            main = shards.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.gravityModifier = 1.5f;
            shape = shards.shape;
            shape.radius = 0.15f;
            FxKit.Spin(shards, 720);
            FxKit.Fade(shards, 0.75f);
            FxKit.Burst(shards, count / 5f);
            shards.Play();

            ParticleSystem sparks = FxKit.Make("MagicSparks", position, null, 0.8f, false, false, White(1), FxTex.Dot, true);
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed * 1.4f);
            shape = sparks.shape;
            shape.radius = 0.1f;
            FxKit.Stretch(sparks, 0.05f, 1);
            FxKit.Drag(sparks, 0.05f);
            FxKit.Burst(sparks, count / 6f);
            sparks.Play();
        }

        public static void Gather(Transform hand, float duration, float radius)
        {
            ParticleSystem wisps = FxKit.Make("MagicGather", hand.position, hand, duration, false, true, Colors(), FxTex.Dot, false);
            var main = wisps.main;
            main.startLifetime = 0.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
            main.startSpeed = -radius / 0.3f;
            var shape = wisps.shape;
            shape.radius = radius;
            shape.radiusThickness = 0;
            var emission = wisps.emission;
            emission.rateOverTime = 70;
            FxKit.Stretch(wisps, 0.12f, 1);
            FxKit.FadeInOut(wisps, 0.3f, 0.85f);
            wisps.Play();

            ParticleSystem smoke = FxKit.Make("MagicGatherSmoke", hand.position, hand, duration, false, true, FxKit.Between(Ink, InkGrey), FxTex.Smoke, false);
            main = smoke.main;
            main.startLifetime = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            main.startSpeed = -radius / 0.5f;
            shape = smoke.shape;
            shape.radius = radius * 0.8f;
            shape.radiusThickness = 0;
            emission = smoke.emission;
            emission.rateOverTime = 22;
            FxKit.Spin(smoke, 200);
            FxKit.FadeInOut(smoke, 0.3f, 0.7f);
            smoke.Play();
        }

        public static void GroundBurst(Vector3 floor, float radius)
        {
            ParticleSystem flash = FxKit.Make("SlamFlash", floor + Vector3.up * 0.5f, null, 0.2f, false, false, White(0.7f), FxTex.Flare, true);
            var main = flash.main;
            main.startLifetime = 0.1f;
            main.startSize = radius * 1.5f;
            main.startSpeed = 0;
            FxKit.Burst(flash, 1);
            flash.Play();

            ParticleSystem ring = FxKit.Make("SlamRing", floor + Vector3.up * 0.06f, null, 0.6f, false, false,
                new ParticleSystem.MinMaxGradient(new Color(0.02f, 0.02f, 0.03f, 0.95f)), FxTex.Ring, false);
            main = ring.main;
            main.startLifetime = 0.45f;
            main.startSize = radius * 2.6f;
            main.startSpeed = 0;
            var shape = ring.shape;
            shape.radius = 0.01f;
            FxKit.Flat(ring);
            FxKit.Grow(ring, 0.15f, 1f);
            FxKit.Fade(ring, 0.3f);
            FxKit.Burst(ring, 1);
            ring.Play();

            ParticleSystem shards = FxKit.Make("SlamShards", floor + Vector3.up * 0.2f, null, 1.5f, false, false, FxKit.Between(Ink, InkGrey), FxTex.Shard, false);
            shards.transform.rotation = Quaternion.LookRotation(Vector3.up);
            main = shards.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.4f, radius * 3.2f);
            main.gravityModifier = 2.5f;
            shape = shards.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 70;
            shape.radius = radius * 0.25f;
            FxKit.Spin(shards, 720);
            FxKit.Fade(shards, 0.8f);
            FxKit.Burst(shards, 36 + radius * 8);
            shards.Play();

            ParticleSystem cloud = FxKit.Make("SlamCloud", floor + Vector3.up * 0.35f, null, 2f, false, false, FxKit.Between(Ink, InkGrey), FxTex.Smoke, false);
            main = cloud.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startColor = FxKit.Between(new Color(0.02f, 0.02f, 0.025f, 0.75f), new Color(0.14f, 0.13f, 0.15f, 0.6f));
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.5f, radius * 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.5f, radius * 1.6f);
            shape = cloud.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.3f;
            shape.rotation = new Vector3(90, 0, 0);
            FxKit.Grow(cloud, 0.5f, 1.7f);
            FxKit.Spin(cloud, 50);
            FxKit.Drag(cloud, 0.07f);
            FxKit.FadeInOut(cloud, 0.05f, 0.4f);
            FxKit.Burst(cloud, 30);
            cloud.Play();

            ParticleSystem rim = FxKit.Make("SlamRim", floor + Vector3.up * 0.08f, null, 0.6f, false, false, White(0.4f), FxTex.Ring, true);
            main = rim.main;
            main.startLifetime = 0.4f;
            main.startSize = radius * 2.9f;
            main.startSpeed = 0;
            shape = rim.shape;
            shape.radius = 0.01f;
            FxKit.Flat(rim);
            FxKit.Grow(rim, 0.15f, 1f);
            FxKit.Fade(rim, 0.25f);
            FxKit.Burst(rim, 1);
            rim.Play();

            ParticleSystem sparks = FxKit.Make("SlamSparks", floor + Vector3.up * 0.3f, null, 1f, false, false, White(1), FxTex.Dot, true);
            sparks.transform.rotation = Quaternion.LookRotation(Vector3.up);
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 2f, radius * 5f);
            main.gravityModifier = 1f;
            shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 60;
            shape.radius = radius * 0.2f;
            FxKit.Stretch(sparks, 0.05f, 1);
            FxKit.Burst(sparks, 30);
            sparks.Play();
        }
    }

    public class RockFlight : MonoBehaviour
    {
        public Vector3 from;
        public Vector3 to;
        public float time;
        float t;
        ParticleSystem trail;

        void Start()
        {
            trail = FxKit.Make("RockTrail", transform.position, transform, 1, true, false,
                FxKit.Between(new Color(0.4f, 0.36f, 0.3f, 0.5f), new Color(0.55f, 0.5f, 0.42f, 0.35f)), FxTex.Smoke, false);
            var main = trail.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = 0;
            var shape = trail.shape;
            shape.radius = 0.3f;
            var emission = trail.emission;
            emission.rateOverDistance = 4;
            FxKit.Grow(trail, 0.7f, 1.8f);
            FxKit.Spin(trail, 60);
            FxKit.Fade(trail, 0.2f);
            trail.Play();
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(time, 0.01f));
            Vector3 p = Vector3.Lerp(from, to, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 2f;
            transform.position = p;
            transform.Rotate(400 * Time.deltaTime, 170 * Time.deltaTime, 0);
            if (k >= 1)
            {
                CombatFx.Dust(to, 2.5f);
                CombatFx.Rubble(to, transform.lossyScale.x);
                if (trail != null)
                {
                    trail.transform.SetParent(null, true);
                    trail.Stop();
                }
                Destroy(gameObject);
            }
        }
    }
}
