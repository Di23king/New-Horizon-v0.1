using System;
using System.Collections.Generic;
using UnityEngine;

namespace NewHorizon.Clouds
{
    /// <summary>
    /// Владеет набором процедурных текстур облаков.
    /// Генерирует их один раз (Awake) и освобождает при уничтожении.
    /// Здесь нет Update — ничего не пересчитывается во время игры.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NHCloudTextureSet : MonoBehaviour
    {
        [SerializeField] private NHCloudSettings settings = new NHCloudSettings();
        [SerializeField] private bool generateOnAwake = true;

        private Texture2D[] textures = Array.Empty<Texture2D>();

        public event Action<NHCloudTextureSet> Generated;

        public NHCloudSettings Settings => settings;
        public bool IsGenerated => textures.Length > 0;
        public int Count => textures.Length;
        public IReadOnlyList<Texture2D> Textures => textures;

        /// <summary>Текстура по индексу (с циклической обёрткой). null, если ещё не сгенерировано.</summary>
        public Texture2D GetTexture(int index)
        {
            if (textures.Length == 0) return null;
            int i = ((index % textures.Length) + textures.Length) % textures.Length;
            return textures[i];
        }

        private void Awake()
        {
            if (generateOnAwake) Generate();
        }

        /// <summary>Пересоздаёт набор. Вызывать только по событию (загрузка, смена качества), не каждый кадр.</summary>
        [ContextMenu("Regenerate")]
        public void Generate()
        {
            Release();
            textures = NHCloudTextureGenerator.Generate(settings);
            Generated?.Invoke(this);
        }

        public void Release()
        {
            for (int i = 0; i < textures.Length; i++)
            {
                if (textures[i] == null) continue;
                if (Application.isPlaying) Destroy(textures[i]);
                else DestroyImmediate(textures[i]);
            }
            textures = Array.Empty<Texture2D>();
        }

        private void OnDestroy() => Release();

        private void OnValidate() => settings?.Sanitize();
    }
}
