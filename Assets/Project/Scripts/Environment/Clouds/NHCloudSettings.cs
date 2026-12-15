using System;
using UnityEngine;

namespace NewHorizon.Clouds
{
    public enum NHCloudResolution
    {
        R128 = 128,
        R256 = 256,
        R512 = 512,
        R1024 = 1024
    }

    public enum NHCloudMode
    {
        /// <summary>Ѕесшовна€ текстура (Repeat) Ч дл€ сло€ неба.</summary>
        Tileable,
        /// <summary>ќдиночное облако с м€гким затуханием к кра€м (Clamp) Ч дл€ спрайтов/билбордов.</summary>
        Sprite
    }

    public enum NHCloudFormat
    {
        /// <summary>1 канал, 8 бит. ѕлотность в R. ћинимум пам€ти (рекомендуетс€).</summary>
        R8,
        /// <summary>Ѕелый цвет + плотность в альфа-канале. ƒл€ спрайтовых/частичных шейдеров. x4 пам€ти.</summary>
        RGBA32
    }

    [Serializable]
    public class NHCloudSettings
    {
        [Header("“екстура")]
        public NHCloudResolution resolution = NHCloudResolution.R512;
        public NHCloudMode mode = NHCloudMode.Tileable;
        public NHCloudFormat format = NHCloudFormat.R8;
        [Range(1, 16)] public int variations = 4;
        public bool generateMipMaps = true;
        public FilterMode filterMode = FilterMode.Trilinear;
        [Range(1, 8)] public int anisoLevel = 2;

        [Header("Ўум")]
        public int seed = 1337;
        [Range(1, 16)] public int baseFrequency = 3;
        [Range(1, 8)] public int octaves = 5;
        [Range(2, 3)] public int lacunarity = 2;
        [Range(0.3f, 0.7f)] public float gain = 0.5f;
        [Tooltip("0 Ч гладкие волны, 1 Ч Ђкучевыеї выпуклости со складками между ними.")]
        [Range(0f, 1f)] public float billow = 0.5f;

        [Header("ƒеформаци€ формы")]
        [Range(0f, 0.5f)] public float warpStrength = 0.18f;
        [Range(1, 6)] public int warpFrequency = 2;

        [Header("ѕлотность")]
        [Tooltip("ƒол€ неба, покрыта€ облаками.")]
        [Range(0f, 1f)] public float coverage = 0.5f;
        [Tooltip("ћ€гкость краЄв: больше Ч размытее.")]
        [Range(0.02f, 0.6f)] public float softness = 0.2f;
        [Tooltip("ћножитель непрозрачности €дра облака.")]
        [Range(0.2f, 3f)] public float density = 1.2f;

        [Header("–ежим Sprite")]
        [Tooltip("Ўирина зоны затухани€ от центра к краю.")]
        [Range(0.1f, 1f)] public float spriteEdgeFade = 0.55f;
        [Tooltip("—плюснутость по вертикали (облака обычно шире, чем выше).")]
        [Range(1f, 3f)] public float spriteFlatness = 1.6f;
        [Tooltip("—мещает плотность к центру, чтобы получалась цельна€ форма.")]
        [Range(0f, 0.8f)] public float spriteCoreBias = 0.35f;

        public void Sanitize()
        {
            variations = Mathf.Clamp(variations, 1, 16);
            anisoLevel = Mathf.Clamp(anisoLevel, 1, 8);
            baseFrequency = Mathf.Clamp(baseFrequency, 1, 16);
            octaves = Mathf.Clamp(octaves, 1, 8);
            lacunarity = Mathf.Clamp(lacunarity, 2, 3);
            gain = Mathf.Clamp(gain, 0.3f, 0.7f);
            billow = Mathf.Clamp01(billow);
            warpStrength = Mathf.Clamp(warpStrength, 0f, 0.5f);
            warpFrequency = Mathf.Clamp(warpFrequency, 1, 6);
            coverage = Mathf.Clamp01(coverage);
            softness = Mathf.Clamp(softness, 0.02f, 0.6f);
            density = Mathf.Clamp(density, 0.2f, 3f);
            spriteEdgeFade = Mathf.Clamp(spriteEdgeFade, 0.1f, 1f);
            spriteFlatness = Mathf.Clamp(spriteFlatness, 1f, 3f);
            spriteCoreBias = Mathf.Clamp(spriteCoreBias, 0f, 0.8f);
        }
    }
}
