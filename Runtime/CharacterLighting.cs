using UnityEngine;

namespace PapaNov.Humagen
{
    /// <summary>Lighting preset of the skin, face, hair and clothing shaders.</summary>
    public enum CharacterLightingMode
    {
        /// <summary>Main and additional lights, shadows, light probes and reflection probes of the scene.</summary>
        Scene = 0,
        /// <summary>Analytic portrait lighting relative to the camera, independent of the scene.</summary>
        Studio = 1
    }

    /// <summary>
    /// Selects how every character is lit. <see cref="Mode"/> is a global shader value
    /// and defaults to <see cref="CharacterLightingMode.Scene"/>. Add the component to a
    /// scene to apply a preset while it is enabled. Disabling it restores the previous mode.
    /// </summary>
    [AddComponentMenu("Humagen/Character Lighting")]
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CharacterLighting : MonoBehaviour
    {
        static readonly int PresetId = Shader.PropertyToID("_HumagenStudio");

        [SerializeField, Tooltip("Scene uses the render pipeline's lights, shadows and probes. Studio keeps the demo's portrait light.")]
        CharacterLightingMode mode = CharacterLightingMode.Scene;
        CharacterLightingMode previous;
        bool applied;

        /// <summary>Global lighting preset for all characters, in Built-in and URP.</summary>
        public static CharacterLightingMode Mode
        {
            get => Shader.GetGlobalFloat(PresetId) > .5f ? CharacterLightingMode.Studio : CharacterLightingMode.Scene;
            set => Shader.SetGlobalFloat(PresetId, value == CharacterLightingMode.Studio ? 1 : 0);
        }

        /// <summary>Preset applied while this component is enabled.</summary>
        public CharacterLightingMode Preset { get => mode; set { mode = value; if (applied) Mode = value; } }

        void OnEnable()
        {
            previous = Mode;
            applied = true;
            Mode = mode;
        }

        void OnDisable()
        {
            if (!applied) return;
            applied = false;
            Mode = previous;
        }

        void OnValidate()
        {
            if (applied) Mode = mode;
        }
    }
}
