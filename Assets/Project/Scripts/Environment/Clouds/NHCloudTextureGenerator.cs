using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace NewHorizon.Clouds
{
    /// <summary>
    /// Генерация процедурных 2D-текстур облаков.
    /// Все вариации считаются параллельно в Burst-джобах, затем загружаются в GPU
    /// и становятся нечитаемыми (память CPU освобождается).
    /// Вызывать из Awake/Start/загрузки сцены — не из Update.
    /// </summary>
    public static class NHCloudTextureGenerator
    {
        public static Texture2D[] Generate(NHCloudSettings settings)
        {
            settings.Sanitize();

            int res = (int)settings.resolution;
            int pixelCount = res * res;
            int count = settings.variations;
            bool rgba = settings.format == NHCloudFormat.RGBA32;
            bool sprite = settings.mode == NHCloudMode.Sprite;

            var handles = new NativeArray<JobHandle>(count, Allocator.Temp);
            var density = new NativeArray<byte>[count];
            var colors = rgba ? new NativeArray<Color32>[count] : null;

            for (int i = 0; i < count; i++)
            {
                uint seed = (uint)(settings.seed + i * 7919);
                var rng = new Unity.Mathematics.Random(math.max(1u, math.hash(new uint2(seed, 0x9E3779B9u))));

                density[i] = new NativeArray<byte>(pixelCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);

                var job = new CloudDensityJob
                {
                    resolution = res,
                    output = density[i],

                    seedOffset = rng.NextFloat2(0f, 100f),
                    warpOffsetA = rng.NextFloat2(0f, 100f),
                    warpOffsetB = rng.NextFloat2(0f, 100f),

                    baseFrequency = settings.baseFrequency,
                    octaves = settings.octaves,
                    lacunarity = settings.lacunarity,
                    gain = settings.gain,
                    billow = settings.billow,

                    warpStrength = settings.warpStrength,
                    warpFrequency = settings.warpFrequency,

                    threshold = math.lerp(0.68f, 0.32f, settings.coverage),
                    softness = settings.softness,
                    density = settings.density,

                    sprite = sprite,
                    spriteEdgeFade = settings.spriteEdgeFade,
                    spriteFlatness = settings.spriteFlatness,
                    spriteCoreBias = settings.spriteCoreBias
                };

                JobHandle h = job.Schedule(pixelCount, 64);

                if (rgba)
                {
                    colors[i] = new NativeArray<Color32>(pixelCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                    h = new ExpandToRGBAJob { source = density[i], destination = colors[i] }
                        .Schedule(pixelCount, 256, h);
                }

                handles[i] = h;
            }

            JobHandle.CompleteAll(handles);
            handles.Dispose();

            var result = new Texture2D[count];
            var texFormat = rgba ? TextureFormat.RGBA32 : TextureFormat.R8;

            for (int i = 0; i < count; i++)
            {
                // linear = true: это данные плотности, а не цвет
                var tex = new Texture2D(res, res, texFormat, settings.generateMipMaps, true)
                {
                    name = $"NH_Cloud_{settings.mode}_{res}_{i:00}",
                    wrapMode = sprite ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                    filterMode = settings.filterMode,
                    anisoLevel = settings.anisoLevel
                };

                if (rgba) tex.SetPixelData(colors[i], 0);
                else tex.SetPixelData(density[i], 0);

                // updateMipmaps = true, makeNoLongerReadable = true
                tex.Apply(settings.generateMipMaps, true);
                result[i] = tex;

                density[i].Dispose();
                if (rgba) colors[i].Dispose();
            }

            return result;
        }

        [BurstCompile]
        private struct CloudDensityJob : IJobParallelFor
        {
            public int resolution;
            [WriteOnly] public NativeArray<byte> output;

            public float2 seedOffset;
            public float2 warpOffsetA;
            public float2 warpOffsetB;

            public float baseFrequency;
            public int octaves;
            public float lacunarity;
            public float gain;
            public float billow;

            public float warpStrength;
            public float warpFrequency;

            public float threshold;
            public float softness;
            public float density;

            public bool sprite;
            public float spriteEdgeFade;
            public float spriteFlatness;
            public float spriteCoreBias;

            public void Execute(int index)
            {
                int x = index % resolution;
                int y = index / resolution;
                float2 uv = (new float2(x, y) + 0.5f) / resolution;

                // Доменная деформация: ломает «шумовую» регулярность, даёт органичные формы.
                // Периодична по uv -> бесшовность сохраняется.
                float2 p = uv;
                if (warpStrength > 0f)
                {
                    float2 wp = uv * warpFrequency;
                    float2 rep = new float2(warpFrequency);
                    float2 w = new float2(
                        noise.pnoise(wp + warpOffsetA, rep),
                        noise.pnoise(wp + warpOffsetB, rep));
                    p += w * warpStrength;
                }

                // fBm из периодического шума Перлина (частота — целое число => период = 1)
                float sum = 0f, amp = 1f, norm = 0f, freq = baseFrequency;
                for (int o = 0; o < octaves; o++)
                {
                    float n = noise.pnoise(p * freq + seedOffset + o * 17.31f, new float2(freq));
                    float smooth = n * 0.5f + 0.5f;
                    float bump = math.saturate(math.abs(n) * 1.8f);
                    sum += math.lerp(smooth, bump, billow) * amp;
                    norm += amp;
                    amp *= gain;
                    freq *= lacunarity;
                }
                float v = sum / norm;

                float2 q = uv * 2f - 1f;
                q.y *= spriteFlatness;

                if (sprite)
                    v += (0.6f - math.length(q)) * spriteCoreBias;

                // Порог + мягкий переход (smoothstep) = мягкие края
                float t = math.saturate((v - threshold) / softness);
                float d = t * t * (3f - 2f * t);
                d = math.saturate(d * density);

                if (sprite)
                {
                    // Неровная граница облака + гарантированный ноль на краях текстуры
                    float r = math.length(q) + (v - 0.5f) * 0.4f;
                    float radial = 1f - math.smoothstep(1f - spriteEdgeFade, 1f, r);
                    float2 box = math.abs(uv * 2f - 1f);
                    float border = 1f - math.smoothstep(0.85f, 1f, math.max(box.x, box.y));
                    d *= radial * border;
                }

                // Лёгкий дизеринг против бэндинга в 8 битах
                float h = math.frac(math.sin(math.dot(new float2(x, y), new float2(12.9898f, 78.233f))) * 43758.5453f);
                d += (h - 0.5f) / 255f;

                output[index] = (byte)(math.saturate(d) * 255f + 0.5f);
            }
        }

        [BurstCompile]
        private struct ExpandToRGBAJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> source;
            [WriteOnly] public NativeArray<Color32> destination;

            public void Execute(int index)
            {
                destination[index] = new Color32(255, 255, 255, source[index]);
            }
        }
    }
}
