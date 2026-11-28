using UnityEditor;
using UnityEngine;

namespace WonderGlobes.Editor
{
    public static class WorkshopLightingPreview
    {
        [MenuItem("Wonder Globes/Lighting/Day")]
        public static void Day() => Preview(0);

        [MenuItem("Wonder Globes/Lighting/Night")]
        public static void Night() => Preview(1);

        private static void Preview(float amount)
        {
            var atmosphere = Object.FindAnyObjectByType<WorkshopAmbience>();
            if (atmosphere == null) return;
            if (!EditorApplication.isPlaying)
                Undo.RecordObject(atmosphere, "Change workshop lighting");
            atmosphere.Night = amount;
        }
    }
}
