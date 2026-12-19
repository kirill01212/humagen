using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    /// <summary>Scene uses compact hair geometry. Portrait retains full strand density.</summary>
    public enum DetailProfile { Scene, Portrait }

    /// <summary>Serializable parameters. A missing outfit selects the Base look: briefs only.</summary>
    [Serializable]
    public partial struct CharacterPreset
    {
        public Build build;
        public string[] outfit;
        public DetailProfile detail;

        public static readonly string[] Looks = { "Everyday", "Field", "Dive", "Utility", "Layered", "Thermal", "Base" };

        public static string[] Outfit(int index) => index switch
        {
            0 => new[] { "shore-tee", "cargo-shorts", "deck-shoes" },
            1 => new[] { "wood-coat", "wood-pants", "deck-shoes" },
            2 => new[] { "dive-full" },
            3 => new[] { "wood-coat", "wood-pants", "plate-carrier", "deck-shoes" },
            4 => new[] { "dive-full", "orange-pfd", "deck-shoes" },
            5 => new[] { "thermal-base", "deck-shoes" },
            6 => Array.Empty<string>(),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        public static CharacterPreset Example(int index)
        {
            var (face, height, mass, muscle, frame, look) = index switch
            {
                0 => (4, 1.66f, 47f, .30f, .32f, 0),
                1 => (1, 1.78f, 65f, .51f, .44f, 1),
                2 => (1, 1.75f, 70f, .85f, .50f, 4),
                3 => (4, 1.60f, 72f, .30f, .55f, 5),
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
            var body = CharBuilds.Get(face);
            body.Delta = default;
            body.Height = height;
            body.Mass = mass;
            body.Muscle = muscle;
            body.Frame = frame;
            if (index == 2) body.Face = CharBuilds.Get(2).Face;
            if (index == 3) body.Face = CharBuilds.Get(3).Face;
            body.Face = body.FittedFace();
            return new CharacterPreset { build = body, outfit = Outfit(look) };
        }

        /// <summary>Index of the Base look (briefs only) in <see cref="Looks"/>.</summary>
        public const int BaseLook = 6;

        /// <summary>A random build in one of the dressed looks. Never selects <see cref="BaseLook"/>.</summary>
        public static CharacterPreset Random(int seed)
        {
            // Seeds that drew a dressed look in 1.0 keep it. Only a Base draw
            // takes the next number from the same sequence.
            var pick = new System.Random(seed);
            int look = pick.Next(Looks.Length);
            if (look == BaseLook) look = pick.Next(BaseLook);
            return new CharacterPreset { build = Build.Random(seed), outfit = Outfit(look) };
        }

        /// <summary>Set both controls in one operation to prevent BMI drift as height changes.</summary>
        public void Resize(float height, float bmi)
        {
            build.Height = Mathf.Clamp(height, 1.5f, 1.95f);
            build.Mass = Mathf.Clamp(bmi, 17, 36) * (build.Height * build.Height);
        }

        CharacterPreset Validated()
        {
            if (detail != DetailProfile.Scene && detail != DetailProfile.Portrait)
                throw new ArgumentOutOfRangeException(nameof(detail));
            Build.Resolve(build);
            build.Face = build.FittedFace();
            var ids = outfit ?? Array.Empty<string>();
            if (ids.Length > Slots) throw new ArgumentException("Too many clothing slots");
            _ = new Wardrobe.Outfit(Wardrobe.WithBase(ids));
            return new CharacterPreset { build = build, outfit = (string[])ids.Clone(), detail = detail };
        }

        public string ToJson() => JsonUtility.ToJson(Validated(), true);

        public static CharacterPreset FromJson(string json) => JsonUtility.FromJson<CharacterPreset>(FaceSpec.UpgradeJson(json)).Validated();

        /// <summary>Apply a face-only edit to a figure created from the previous preset.
        /// Returns false when the outfit, body, skin pigment or profile needs a full rebuild.</summary>
        public bool TryUpdateFace(Figure figure, CharacterPreset previous)
        {
            if (figure == null || !figure.Root || figure.Detail != detail || previous.detail != detail)
                return false;
            if (build.Face.skinRGB != previous.build.Face.skinRGB) return false;
            var now = outfit ?? Array.Empty<string>();
            var before = previous.outfit ?? Array.Empty<string>();
            if (now.Length != before.Length) return false;
            for (int i=0; i<now.Length; i++) if (now[i] != before[i]) return false;
            var body = build;
            body.Face = previous.build.Face;
            if (body.Serialize() != previous.build.Serialize()) return false;
            var face = build.FittedFace();
            if (!figure.CurrentFace.Equals(face)) figure.SetFace(face);
            return true;
        }

        public Figure Create(Transform parent = null) => CreatePosed(0, parent);

        /// <summary>Construct directly in the requested pose without fitting the arms twice.</summary>
        public Figure CreatePosed(float armLift, Transform parent = null)
        {
            if (!float.IsFinite(armLift)) throw new ArgumentOutOfRangeException(nameof(armLift));
            return new Figure(parent, build, Validated().outfit, detail, Mathf.Clamp01(armLift));
        }
    }
}
