using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

public enum OceanQuality
{
    Low = 0,     // 3 слоя волн, без второго слоя ряби
    Medium = 1,  // 5 слоёв волн, ряби два слоя
    High = 2     // все слои волн, ряби два слоя
}

/// <summary>
/// Один слой волны. Направление не нормализуется (как в прежней версии):
/// фаза = dot(direction, xz) * waveFrequency * frequencyScale + время * waveSpeed * speedScale.
/// </summary>
[Serializable]
public struct WaveLayer
{
    public Vector2 direction;
    [Min(0f)] public float frequencyScale;
    [Min(0f)] public float amplitude;
    public float speedScale;

    public WaveLayer(float dx, float dz, float frequencyScale, float amplitude, float speedScale)
    {
        direction = new Vector2(dx, dz);
        this.frequencyScale = frequencyScale;
        this.amplitude = amplitude;
        this.speedScale = speedScale;
    }
}

/// <summary>
/// Океан: несколько слоёв волн (Burst-джоб, аналитические нормали, без RecalculateNormals)
/// + мелкая рябь через два scroll-слоя нормалей на том же URP/Lit материале, поэтому SSR продолжает работать.
/// MeshCollider на объекте не трогается.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
public class OceanWaveSurface : MonoBehaviour
{
    private const int MaxLayers = 16;

    [Header("Ocean Settings")]
    [SerializeField] private float oceanSize = 200f;
    [SerializeField] private int resolution = 150;

    [Header("Wave Settings")]
    [SerializeField] private float waveHeight = 0.8f;
    [SerializeField] private float waveFrequency = 0.045f;
    [SerializeField] private float waveSpeed = 1.2f;

    [Header("Quality")]
    [SerializeField] private OceanQuality quality = OceanQuality.High;

    [Header("Wave Layers (пусто = стандартный набор, меню ⋮ -> Fill Default Layers)")]
    [SerializeField] private WaveLayer[] layers;

    [Header("Surface Detail (рябь через нормали, SSR сохраняется)")]
    [SerializeField] private bool enableDetailNormals = true;
    [Tooltip("Размер одного тайла крупной ряби, метры.")]
    [SerializeField, Min(1f)] private float normalTileMeters = 18f;
    [SerializeField, Range(0f, 2f)] private float normalStrength = 0.6f;
    [Tooltip("Скорость сдвига крупной ряби, м/с (X, Z).")]
    [SerializeField] private Vector2 normalScrollSpeed = new Vector2(0.35f, 0.15f);

    [Tooltip("Размер одного тайла мелкой ряби, метры.")]
    [SerializeField, Min(0.5f)] private float detailTileMeters = 5f;
    [SerializeField, Range(0f, 2f)] private float detailStrength = 0.45f;
    [Tooltip("Скорость сдвига мелкой ряби, м/с (X, Z).")]
    [SerializeField] private Vector2 detailScrollSpeed = new Vector2(-0.2f, 0.45f);

    private struct WaveData
    {
        public float2 direction;
        public float k;
        public float amplitude;
        public float phase;
    }

    [BurstCompile]
    private struct OceanWaveJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float2> basePositions;
        [ReadOnly] public NativeArray<WaveData> waves;
        public int waveCount;

        [WriteOnly] public NativeArray<float3> vertices;
        [WriteOnly] public NativeArray<float3> normals;

        public void Execute(int i)
        {
            float2 p = basePositions[i];

            float h = 0f;
            float dhx = 0f;
            float dhz = 0f;

            for (int w = 0; w < waveCount; w++)
            {
                WaveData d = waves[w];

                float phase = math.dot(d.direction, p) * d.k + d.phase;
                math.sincos(phase, out float s, out float c);

                h += s * d.amplitude;

                float slope = c * d.amplitude * d.k;
                dhx += slope * d.direction.x;
                dhz += slope * d.direction.y;
            }

            vertices[i] = new float3(p.x, h, p.y);
            normals[i] = math.normalize(new float3(-dhx, 1f, -dhz));
        }
    }

    private Mesh oceanMesh;
    private MeshRenderer meshRenderer;
    private Material materialInstance;
    private Texture2D mainNormalTexture;
    private Texture2D detailNormalTexture;

    private NativeArray<float2> basePositions;
    private NativeArray<float3> vertexBuffer;
    private NativeArray<float3> normalBuffer;
    private NativeArray<WaveData> waveBuffer;

    private JobHandle jobHandle;
    private bool jobScheduled;
    private bool initialized;
    private int vertexCount;
    private int activeWaveCount;
    private float boundsHeight;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
    private static readonly int DetailAlbedoMapId = Shader.PropertyToID("_DetailAlbedoMap");
    private static readonly int DetailNormalMapId = Shader.PropertyToID("_DetailNormalMap");
    private static readonly int DetailNormalScaleId = Shader.PropertyToID("_DetailNormalMapScale");

    public OceanQuality Quality
    {
        get => quality;
        set => quality = value;
    }

    public void SetQuality(OceanQuality newQuality)
    {
        quality = newQuality;
    }

    private static WaveLayer[] CreateDefaultLayers()
    {
        // Первые пять слоёв повторяют прежнюю формулу (волны 1-4 и рябь).
        return new[]
        {
            new WaveLayer( 1.0f,  0.3f, 1.0f, 0.45f,  1.0f),
            new WaveLayer(-0.4f,  1.0f, 1.5f, 0.28f, -0.8f),
            new WaveLayer( 0.5f, -1.0f, 2.2f, 0.16f,  1.3f),
            new WaveLayer( 1.0f,  1.0f, 3.5f, 0.08f, -1.8f),
            new WaveLayer( 1.0f, -0.7f, 6.0f, 0.03f,  2.5f),
            new WaveLayer(-0.8f, -0.6f, 9.5f, 0.02f, -3.1f),
            new WaveLayer( 0.3f,  1.0f, 14f,  0.012f, 3.7f)
        };
    }

    [ContextMenu("Fill Default Layers")]
    private void FillDefaultLayers()
    {
        layers = CreateDefaultLayers();
    }

    private void OnValidate()
    {
        resolution = Mathf.Clamp(resolution, 8, 1000);
        oceanSize = Mathf.Max(1f, oceanSize);
    }

    private void Awake()
    {
        meshRenderer = GetComponent<MeshRenderer>();

        GenerateOceanMesh();
        SetupSurfaceDetail();

        initialized = true;
    }

    private void OnDisable()
    {
        CompleteJob();
    }

    private void OnDestroy()
    {
        CompleteJob();
        initialized = false;

        if (basePositions.IsCreated) basePositions.Dispose();
        if (vertexBuffer.IsCreated) vertexBuffer.Dispose();
        if (normalBuffer.IsCreated) normalBuffer.Dispose();
        if (waveBuffer.IsCreated) waveBuffer.Dispose();

        if (oceanMesh != null) Destroy(oceanMesh);
        if (materialInstance != null) Destroy(materialInstance);
        if (mainNormalTexture != null) Destroy(mainNormalTexture);
        if (detailNormalTexture != null) Destroy(detailNormalTexture);
    }

    private void Update()
    {
        if (!initialized)
            return;

        // Если прошлый джоб не был завершён (например, компонент выключали), завершаем.
        CompleteJob();

        UpdateWaveBuffer();

        OceanWaveJob job = new OceanWaveJob
        {
            basePositions = basePositions,
            waves = waveBuffer,
            waveCount = activeWaveCount,
            vertices = vertexBuffer,
            normals = normalBuffer
        };

        jobHandle = job.Schedule(vertexCount, 256);
        jobScheduled = true;

        UpdateSurfaceDetail();
    }

    private void LateUpdate()
    {
        if (!initialized || !jobScheduled)
            return;

        CompleteJob();

        oceanMesh.SetVertices(vertexBuffer);
        oceanMesh.SetNormals(normalBuffer);
    }

    private void CompleteJob()
    {
        if (!jobScheduled)
            return;

        jobHandle.Complete();
        jobScheduled = false;
    }

    // ------------------------------------------------------------------
    //  Mesh
    // ------------------------------------------------------------------

    private void GenerateOceanMesh()
    {
        resolution = Mathf.Clamp(resolution, 8, 1000);

        int side = resolution + 1;
        vertexCount = side * side;

        Vector3[] vertices = new Vector3[vertexCount];
        Vector3[] normals = new Vector3[vertexCount];
        Vector4[] tangents = new Vector4[vertexCount];
        Vector2[] uvs = new Vector2[vertexCount];
        int[] triangles = new int[resolution * resolution * 6];

        basePositions = new NativeArray<float2>(vertexCount, Allocator.Persistent);
        vertexBuffer = new NativeArray<float3>(vertexCount, Allocator.Persistent);
        normalBuffer = new NativeArray<float3>(vertexCount, Allocator.Persistent);
        waveBuffer = new NativeArray<WaveData>(MaxLayers, Allocator.Persistent);

        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                int index = z * side + x;

                float xPosition = ((float)x / resolution - 0.5f) * oceanSize;
                float zPosition = ((float)z / resolution - 0.5f) * oceanSize;

                vertices[index] = new Vector3(xPosition, 0f, zPosition);
                normals[index] = Vector3.up;
                tangents[index] = new Vector4(1f, 0f, 0f, -1f);
                uvs[index] = new Vector2((float)x / resolution, (float)z / resolution);

                basePositions[index] = new float2(xPosition, zPosition);
            }
        }

        int triangleIndex = 0;

        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int a = z * side + x;
                int b = a + 1;
                int c = a + side;
                int d = c + 1;

                triangles[triangleIndex++] = a;
                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = b;

                triangles[triangleIndex++] = b;
                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = d;
            }
        }

        oceanMesh = new Mesh();
        oceanMesh.name = "Generated Ocean Mesh";
        oceanMesh.MarkDynamic();

        if (vertexCount > 65000)
            oceanMesh.indexFormat = IndexFormat.UInt32;

        oceanMesh.vertices = vertices;
        oceanMesh.normals = normals;
        oceanMesh.tangents = tangents;
        oceanMesh.uv = uvs;
        oceanMesh.triangles = triangles;

        GetComponent<MeshFilter>().sharedMesh = oceanMesh;

        UpdateWaveBuffer();
        UpdateBounds();
    }

    private void UpdateBounds()
    {
        float maxHeight = 0.5f;

        WaveLayer[] source = GetSourceLayers();

        for (int i = 0; i < source.Length && i < MaxLayers; i++)
            maxHeight += Mathf.Abs(source[i].amplitude) * Mathf.Abs(waveHeight);

        boundsHeight = maxHeight;

        oceanMesh.bounds = new Bounds(
            Vector3.zero,
            new Vector3(oceanSize, boundsHeight * 2f, oceanSize));
    }

    // ------------------------------------------------------------------
    //  Волны
    // ------------------------------------------------------------------

    private WaveLayer[] GetSourceLayers()
    {
        if (layers == null || layers.Length == 0)
            layers = CreateDefaultLayers();

        return layers;
    }

    private int GetLayerLimit()
    {
        switch (quality)
        {
            case OceanQuality.Low: return 3;
            case OceanQuality.Medium: return 5;
            default: return MaxLayers;
        }
    }

    private void UpdateWaveBuffer()
    {
        if (!waveBuffer.IsCreated)
            return;

        WaveLayer[] source = GetSourceLayers();
        int count = Mathf.Min(source.Length, Mathf.Min(MaxLayers, GetLayerLimit()));

        double time = Time.timeAsDouble;
        const double TwoPi = Math.PI * 2.0;

        for (int i = 0; i < count; i++)
        {
            WaveLayer layer = source[i];

            double omega = waveSpeed * layer.speedScale;

            WaveData data;
            data.direction = new float2(layer.direction.x, layer.direction.y);
            data.k = waveFrequency * layer.frequencyScale;
            data.amplitude = layer.amplitude * waveHeight;
            data.phase = (float)((time * omega) % TwoPi);

            waveBuffer[i] = data;
        }

        activeWaveCount = count;
    }

    // ------------------------------------------------------------------
    //  Рябь (нормали) на URP/Lit: SSR остаётся рабочим
    // ------------------------------------------------------------------

    private void SetupSurfaceDetail()
    {
        if (!enableDetailNormals || meshRenderer == null)
            return;

        Material source = meshRenderer.sharedMaterial;

        if (source == null || !source.HasProperty(BumpMapId) || !source.HasProperty(DetailNormalMapId))
        {
            Debug.LogWarning("[Ocean] Материал не поддерживает нормали (нужен Universal Render Pipeline/Lit). Рябь отключена.", this);
            return;
        }

        mainNormalTexture = CreateNormalTexture(256, 1337, 2, 8, 28, 0.55f, "Ocean Normal (main)");
        detailNormalTexture = CreateNormalTexture(256, 7331, 6, 24, 32, 0.55f, "Ocean Normal (detail)");

        materialInstance = new Material(source);
        materialInstance.name = source.name + " (Runtime)";
        meshRenderer.sharedMaterial = materialInstance;

        materialInstance.SetTexture(BumpMapId, mainNormalTexture);
        materialInstance.SetTexture(DetailNormalMapId, detailNormalTexture);
        materialInstance.EnableKeyword("_NORMALMAP");
    }

    private void UpdateSurfaceDetail()
    {
        if (materialInstance == null)
            return;

        bool useDetail = quality != OceanQuality.Low;

        materialInstance.SetFloat(BumpScaleId, normalStrength);
        materialInstance.SetFloat(DetailNormalScaleId, useDetail ? detailStrength : 0f);

        if (useDetail)
            materialInstance.EnableKeyword("_DETAIL_MULX2");
        else
            materialInstance.DisableKeyword("_DETAIL_MULX2");

        Vector3 scale = transform.lossyScale;
        float worldX = oceanSize * Mathf.Abs(scale.x);
        float worldZ = oceanSize * Mathf.Abs(scale.z);

        double time = Time.timeAsDouble;

        Vector2 mainTiling = new Vector2(worldX / normalTileMeters, worldZ / normalTileMeters);
        Vector2 mainOffset = new Vector2(
            Fraction(time * normalScrollSpeed.x / normalTileMeters),
            Fraction(time * normalScrollSpeed.y / normalTileMeters));

        Vector2 detailTiling = new Vector2(worldX / detailTileMeters, worldZ / detailTileMeters);
        Vector2 detailOffset = new Vector2(
            Fraction(time * detailScrollSpeed.x / detailTileMeters),
            Fraction(time * detailScrollSpeed.y / detailTileMeters));

        // В URP/Lit основная карта нормалей использует _BaseMap_ST,
        // а детальная — _DetailAlbedoMap_ST.
        materialInstance.SetTextureScale(BaseMapId, mainTiling);
        materialInstance.SetTextureOffset(BaseMapId, mainOffset);
        materialInstance.SetTextureScale(DetailAlbedoMapId, detailTiling);
        materialInstance.SetTextureOffset(DetailAlbedoMapId, detailOffset);
    }

    private static float Fraction(double value)
    {
        return (float)(value - Math.Floor(value));
    }

    /// <summary>
    /// Бесшовная карта нормалей из суммы синусоид с целочисленными волновыми векторами
    /// (тайлится без швов). Нормализуется по среднеквадратичному наклону.
    /// </summary>
    private static Texture2D CreateNormalTexture(
        int size, int seed, int minFrequency, int maxFrequency, int components, float targetSlope, string textureName)
    {
        System.Random rng = new System.Random(seed);

        float[] fx = new float[components];
        float[] fy = new float[components];
        float[] amp = new float[components];
        float[] phase = new float[components];

        int created = 0;
        int guard = 0;

        while (created < components && guard++ < components * 50)
        {
            double angle = rng.NextDouble() * Math.PI * 2.0;
            int magnitude = rng.Next(minFrequency, maxFrequency + 1);

            int ix = (int)Math.Round(Math.Cos(angle) * magnitude);
            int iy = (int)Math.Round(Math.Sin(angle) * magnitude);

            if (ix == 0 && iy == 0)
                continue;

            float length = Mathf.Sqrt(ix * ix + iy * iy);

            fx[created] = ix;
            fy[created] = iy;
            amp[created] = (0.6f + 0.4f * (float)rng.NextDouble()) / Mathf.Pow(length, 1.3f);
            phase[created] = (float)(rng.NextDouble() * Math.PI * 2.0);
            created++;
        }

        float[] slopeX = new float[size * size];
        float[] slopeY = new float[size * size];
        double sumSquares = 0.0;

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;

            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;

                float sx = 0f;
                float sy = 0f;

                for (int c = 0; c < created; c++)
                {
                    float angleArg = (fx[c] * u + fy[c] * v) * Mathf.PI * 2f + phase[c];
                    float cos = Mathf.Cos(angleArg) * amp[c];

                    sx += cos * fx[c];
                    sy += cos * fy[c];
                }

                int index = y * size + x;
                slopeX[index] = sx;
                slopeY[index] = sy;
                sumSquares += sx * sx + sy * sy;
            }
        }

        float rms = (float)Math.Sqrt(sumSquares / (size * size));
        float normalizer = rms > 1e-6f ? targetSlope / rms : 1f;

        Color32[] pixels = new Color32[size * size];

        for (int i = 0; i < pixels.Length; i++)
        {
            Vector3 n = new Vector3(-slopeX[i] * normalizer, -slopeY[i] * normalizer, 1f).normalized;

            pixels[i] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255),
                255);
        }

        // linear = true: карта нормалей не sRGB.
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        texture.name = textureName;
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Trilinear;
        texture.anisoLevel = 4;
        texture.SetPixels32(pixels);
        texture.Apply(true, true);

        return texture;
    }
}
