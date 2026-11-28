using UnityEngine;

namespace WonderGlobes
{
    public sealed class WorkshopInk : MonoBehaviour
    {
        public Font body;
        public Font serif;
        public Material bodyInk;
        public Material serifInk;

        private void OnEnable()
        {
            Font.textureRebuilt += UpdateAtlas;
            UpdateAtlas(body);
            UpdateAtlas(serif);
        }

        private void OnDisable() => Font.textureRebuilt -= UpdateAtlas;

        private void UpdateAtlas(Font font)
        {
            if (font == body) bodyInk.mainTexture = font.material.mainTexture;
            if (font == serif) serifInk.mainTexture = font.material.mainTexture;
        }
    }
}
