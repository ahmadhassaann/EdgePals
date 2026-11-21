using EdgePals.Data;
using UnityEngine;
using P = EdgePals.EditorTools.Pets.EdgePalsChibiMeshBuilder;

namespace EdgePals.EditorTools.Pets
{
    /// <summary>One pet's design: who it is, how it looks and how it handles.</summary>
    internal sealed class PetRecipe
    {
        public string Id;
        public string Name;
        public PetSpecies Species;
        public Color Primary;
        public Color Secondary;
        public Color Accent;
        public PetStats Stats;
        public string Signature;
        public PetDance Dance;
        public string Voice;
        public float FurLength;
        public bool Spots;
        public bool FloppyEars;
        public PetUnlockRule UnlockRule;
        public int UnlockAmount;
    }

    /// <summary>
    /// The four racers, Shiba-inspired chibi style: big round head (about half the pet's
    /// height), huge glossy eyes, fluffy cheeks, cream chest, chunky paws. Every part is built
    /// in the pet's Body space, facing +Z, feet at y = 0, about 1.15 m tall.
    ///
    /// Bones (index: name, parent): 0 Body, 1 Head (Body), 2 Ear_L (Head), 3 Ear_R (Head),
    /// 4 Leg_FL, 5 Leg_FR, 6 Leg_BL, 7 Leg_BR, 8 Tail (all Body).
    /// </summary>
    internal static class EdgePalsPetRecipes
    {
        public const int Body = 0;
        public const int Head = 1;
        public const int EarL = 2;
        public const int EarR = 3;
        public const int LegFL = 4;
        public const int LegFR = 5;
        public const int LegBL = 6;
        public const int LegBR = 7;
        public const int Tail = 8;

        public static readonly string[] BoneNames = { "Body", "Head", "Ear_L", "Ear_R", "Leg_FL", "Leg_FR", "Leg_BL", "Leg_BR", "Tail" };

        /// <summary>
        /// P10 wardrobe attach points, as children of the bones they move with: on top of the
        /// head, in front of the eyes, round the neck, on the back and at the tail tip. Each
        /// point's +Z faces the way the pet looks, so items are modelled facing +Z.
        /// </summary>
        public static void AddAttachPoints(PetRecipe pet, Transform[] bones)
        {
            Vector3[] rest = BonePositions(pet);
            Vector3 head = rest[Head];
            Vector3 body = rest[Body];

            // A bunny's ears stand on top of its head, so its hat sits a little further back between them.
            Vector3 top = HeadCentre + new Vector3(0f, HeadRadii.y * 0.92f, pet.Species == PetSpecies.Bunny ? -0.04f : 0f);
            Vector3 eyes = new Vector3(0f, 0.86f, HeadCentre.z + HeadRadii.z * 0.94f);
            Vector3 neck = new Vector3(0f, 0.55f, 0.17f);
            Vector3 back = new Vector3(0f, 0.62f, -0.10f);

            AddPoint("AP_Head", bones[Head], top - head);
            AddPoint("AP_Eyes", bones[Head], eyes - head);
            AddPoint("AP_Neck", bones[Body], neck - body);
            AddPoint("AP_Back", bones[Body], back - body);
            AddPoint("AP_Tail", bones[Tail], TailTip(pet));
        }

        private static void AddPoint(string name, Transform parent, Vector3 localPosition)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = localPosition;
        }

        private static readonly Color Nose = new Color(0.26f, 0.15f, 0.16f);
        private static readonly Color PinkNose = new Color(1f, 0.58f, 0.66f);
        private static readonly Color InnerEar = new Color(1f, 0.78f, 0.80f);

        private static readonly Vector3 HeadCentre = new Vector3(0f, 0.82f, 0.15f);
        private static readonly Vector3 HeadRadii = new Vector3(0.33f, 0.30f, 0.29f);
        private static readonly Vector3 MuzzleCentre = new Vector3(0f, 0.73f, 0.40f);

        public static readonly PetRecipe[] All =
        {
            new PetRecipe
            {
                Id = "biscuit", Name = "Biscuit", Species = PetSpecies.Puppy,
                Primary = new Color(0.90f, 0.60f, 0.33f), Secondary = new Color(1f, 0.96f, 0.88f), Accent = new Color(1f, 0.52f, 0.45f),
                Stats = new PetStats { speedMultiplier = 1f, acceleration = 1.05f, laneChangeDuration = 0.95f, slideDuration = 1f,
                    stumbleRecovery = 0.94f, jumpHeight = 1.45f, inputBuffer = 1.12f, coinMagnetRadius = 0f },
                Signature = "happy_bark", Dance = PetDance.Spin, Voice = "puppy", FurLength = 0.055f,
                UnlockRule = PetUnlockRule.Free
            },
            new PetRecipe
            {
                Id = "luna", Name = "Luna", Species = PetSpecies.Cat,
                Primary = new Color(0.72f, 0.68f, 0.86f), Secondary = new Color(0.96f, 0.94f, 1f), Accent = new Color(1f, 0.72f, 0.82f),
                Stats = new PetStats { speedMultiplier = 0.998f, acceleration = 1.1f, laneChangeDuration = 0.86f, slideDuration = 0.95f,
                    stumbleRecovery = 0.9f, jumpHeight = 1.4f, inputBuffer = 1f, coinMagnetRadius = 0f },
                Signature = "cat_dash", Dance = PetDance.TailSwirl, Voice = "kitten", FurLength = 0.045f,
                UnlockRule = PetUnlockRule.FinishRaces, UnlockAmount = 1
            },
            new PetRecipe
            {
                Id = "clover", Name = "Clover", Species = PetSpecies.Bunny,
                Primary = new Color(0.99f, 0.93f, 0.82f), Secondary = new Color(1f, 1f, 1f), Accent = new Color(1f, 0.72f, 0.80f),
                Stats = new PetStats { speedMultiplier = 1f, acceleration = 1f, laneChangeDuration = 1f, slideDuration = 0.95f,
                    stumbleRecovery = 1f, jumpHeight = 1.65f, inputBuffer = 1.5f, coinMagnetRadius = 0f },
                Signature = "super_hop", Dance = PetDance.BunnyHops, Voice = "bunny", FurLength = 0.06f,
                UnlockRule = PetUnlockRule.CollectStars, UnlockAmount = 10
            },
            new PetRecipe
            {
                Id = "pepper", Name = "Pepper", Species = PetSpecies.Puppy,
                Primary = new Color(1f, 0.98f, 0.95f), Secondary = new Color(1f, 0.98f, 0.95f), Accent = new Color(1f, 0.70f, 0.55f),
                Stats = new PetStats { speedMultiplier = 1.005f, acceleration = 1.2f, laneChangeDuration = 1f, slideDuration = 1f,
                    stumbleRecovery = 1.15f, jumpHeight = 1.35f, inputBuffer = 1f, coinMagnetRadius = 0f },
                Signature = "mini_zoomies", Dance = PetDance.Wiggle, Voice = "puppy", FurLength = 0.04f, Spots = true, FloppyEars = true,
                UnlockRule = PetUnlockRule.WinCupTrophies, UnlockAmount = 1
            }
        };

        /// <summary>Bind-pose position of each bone, in Body space.</summary>
        public static Vector3[] BonePositions(PetRecipe pet)
        {
            Vector3 ear;
            if (pet.Species == PetSpecies.Bunny)
            {
                ear = new Vector3(0.09f, 1.07f, 0.08f);
            }
            else if (pet.FloppyEars)
            {
                ear = new Vector3(0.25f, 0.95f, 0.12f);
            }
            else
            {
                ear = new Vector3(0.17f, 1.02f, 0.10f);
            }

            return new[]
            {
                Vector3.zero,
                new Vector3(0f, 0.60f, 0.12f),
                new Vector3(-ear.x, ear.y, ear.z),
                ear,
                new Vector3(-0.14f, 0.30f, 0.15f),
                new Vector3(0.14f, 0.30f, 0.15f),
                new Vector3(-0.14f, 0.30f, -0.19f),
                new Vector3(0.14f, 0.30f, -0.19f),
                new Vector3(0f, 0.46f, -0.34f)
            };
        }

        public static void Build(PetRecipe pet, P b)
        {
            Vector3[] bones = BonePositions(pet);
            Color primary = pet.Primary;
            Color secondary = pet.Secondary;

            // Torso: cream chest and belly, optional spots.
            b.Ellipsoid(new Vector3(0f, 0.42f, -0.04f), new Vector3(0.27f, 0.26f, 0.33f), Quaternion.identity, 12, 8,
                u => P.WithMask(Spot(pet, u, Color.Lerp(primary, secondary,
                    Mathf.Max(P.Smooth(0.35f, 0.75f, u.z), P.Smooth(-0.35f, -0.75f, u.y)))),
                    Mathf.Lerp(0.6f, 1f, P.Smooth(-0.6f, 0.2f, u.y))),
                Body);

            // Head: Shiba-style cream lower face, short fur over the face so the eyes stay clear.
            b.Ellipsoid(HeadCentre, HeadRadii, Quaternion.identity, 14, 10,
                u => P.WithMask(Spot(pet, u, Color.Lerp(primary, secondary, P.Smooth(0.25f, 0.8f, u.z) * P.Smooth(0.15f, -0.45f, u.y))),
                    0.6f * (1f - P.Smooth(0.3f, 0.55f, u.z))),
                Head);

            // Fluffy cheeks, muzzle and nose.
            for (int side = -1; side <= 1; side += 2)
            {
                b.Ellipsoid(new Vector3(0.21f * side, 0.73f, 0.25f), new Vector3(0.13f, 0.11f, 0.11f), Quaternion.identity, 8, 6,
                    P.Solid(secondary, 1f), Head);
            }

            float muzzleScale = pet.Species == PetSpecies.Puppy ? 1f : 0.8f;
            b.Ellipsoid(MuzzleCentre, new Vector3(0.115f, 0.085f, 0.09f) * muzzleScale, Quaternion.identity, 8, 6, P.Solid(secondary, 0f), Head);
            b.Ellipsoid(new Vector3(0f, 0.765f, 0.40f + 0.075f * muzzleScale), new Vector3(0.045f, 0.032f, 0.032f) * muzzleScale,
                Quaternion.identity, 6, 4, P.Solid(pet.Species == PetSpecies.Puppy ? Nose : PinkNose, 0f), Head);

            // Face decals: eyes and blush on the head, mouth on the muzzle.
            b.Patch(HeadCentre, HeadRadii, Quaternion.identity, 46f, 52f, 92f, 8, 5, 0.40f, 1f, Head);
            b.Patch(MuzzleCentre, new Vector3(0.115f, 0.085f, 0.09f) * muzzleScale, Quaternion.identity, 40f, 95f, 145f, 6, 3, 0f, 0.38f, Head, 1.02f);

            BuildEars(pet, b, bones);

            // Chunky legs with cream paws (short fur: no shells).
            for (int leg = LegFL; leg <= LegBR; leg++)
            {
                b.Ellipsoid(bones[leg] + new Vector3(0f, -0.155f, 0f), new Vector3(0.085f, 0.085f, 0.085f), Quaternion.identity, 8, 4,
                    u => P.WithMask(Color.Lerp(primary, secondary, P.Smooth(-0.1f, -0.6f, u.y)), 0f), leg, 0.14f);
            }

            BuildTail(pet, b, bones[Tail]);

            // Fluffy tuft cards for a soft silhouette.
            b.Tuft(new Vector3(0f, 0.46f, 0.27f), 0.22f, 0.17f, Quaternion.Euler(-15f, 0f, 0f), secondary, Body);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Tuft(new Vector3(0.30f * side, 0.68f, 0.24f), 0.13f, 0.12f, Quaternion.Euler(0f, 70f * side, -35f * side), secondary, Head);
            }

            if (pet.Species != PetSpecies.Cat)
            {
                b.Tuft(new Vector3(0f, 1.08f, 0.14f), 0.13f, 0.12f, Quaternion.Euler(-12f, 0f, 0f), primary, Head);
            }
        }

        private static void BuildEars(PetRecipe pet, P b, Vector3[] bones)
        {
            for (int index = EarL; index <= EarR; index++)
            {
                float side = index == EarL ? -1f : 1f;
                Vector3 pivot = bones[index];

                if (pet.Species == PetSpecies.Bunny)
                {
                    Quaternion r = Quaternion.Euler(-8f, 0f, -10f * side);
                    b.Ellipsoid(pivot + r * new Vector3(0f, 0.22f, 0f), new Vector3(0.075f, 0.25f, 0.045f), r, 8, 6, P.Solid(pet.Primary, 0.5f), index);
                    b.Ellipsoid(pivot + r * new Vector3(0f, 0.22f, 0.03f), new Vector3(0.045f, 0.19f, 0.02f), r, 6, 4, P.Solid(InnerEar, 0f), index);
                }
                else if (pet.FloppyEars)
                {
                    Quaternion r = Quaternion.Euler(0f, 0f, -30f * side);
                    b.Ellipsoid(pivot + r * new Vector3(0f, -0.11f, 0f), new Vector3(0.08f, 0.15f, 0.05f), r, 8, 6, P.Solid(pet.Accent, 0.8f), index);
                }
                else
                {
                    bool cat = pet.Species == PetSpecies.Cat;
                    Quaternion r = Quaternion.Euler(cat ? -5f : -8f, 0f, (cat ? -14f : -18f) * side);
                    float radius = cat ? 0.1f : 0.09f;
                    float height = cat ? 0.21f : 0.18f;
                    b.Cone(pivot, radius, height, 0.5f, r, 10, P.WithMask(pet.Primary, 0.45f), index);
                    b.Cone(pivot + r * new Vector3(0f, 0.01f, 0.03f), radius * 0.6f, height * 0.65f, 0.35f, r, 8, P.WithMask(InnerEar, 0f), index);
                }
            }
        }

        private static void BuildTail(PetRecipe pet, P b, Vector3 pivot)
        {
            if (pet.Species == PetSpecies.Bunny)
            {
                b.Ellipsoid(pivot + new Vector3(0f, 0.02f, -0.06f), Vector3.one * 0.11f, Quaternion.identity, 8, 6, P.Solid(pet.Secondary, 1f), Tail);
            }
            else if (pet.Species == PetSpecies.Cat)
            {
                Quaternion r = Quaternion.Euler(-25f, 0f, 0f);
                b.Ellipsoid(pivot + r * new Vector3(0f, 0.2f, 0f), new Vector3(0.042f, 0.042f, 0.042f), r, 8, 4,
                    u => P.WithMask(Color.Lerp(pet.Primary, pet.Secondary, P.Smooth(0.3f, 0.9f, u.y)), 0.7f), Tail, 0.32f);
            }
            else if (pet.Spots)
            {
                Quaternion r = Quaternion.Euler(-50f, 0f, 0f);
                b.Ellipsoid(pivot + r * new Vector3(0f, 0.12f, 0f), new Vector3(0.045f, 0.045f, 0.045f), r, 8, 4,
                    u => P.WithMask(Color.Lerp(pet.Primary, pet.Accent, P.Smooth(0.2f, 0.8f, u.y)), 0.5f), Tail, 0.18f);
            }
            else
            {
                // Shiba plume curling up over the back.
                Quaternion r = Quaternion.Euler(-35f, 0f, 0f);
                b.Ellipsoid(pivot + r * new Vector3(0f, 0.12f, -0.02f), new Vector3(0.10f, 0.15f, 0.10f), r, 8, 6,
                    u => P.WithMask(Color.Lerp(pet.Primary, pet.Secondary, P.Smooth(0.2f, 0.7f, u.z)), 1f), Tail);
            }
        }

        /// <summary>Tip direction of each spring bone in its own bind space (ears and tail).</summary>
        public static Vector3 EarTip(PetRecipe pet, float side)
        {
            if (pet.Species == PetSpecies.Bunny)
            {
                return Quaternion.Euler(-8f, 0f, -10f * side) * new Vector3(0f, 0.44f, 0f);
            }

            if (pet.FloppyEars)
            {
                return Quaternion.Euler(0f, 0f, -30f * side) * new Vector3(0f, -0.24f, 0f);
            }

            return Quaternion.Euler(-6f, 0f, -16f * side) * new Vector3(0f, 0.2f, 0f);
        }

        public static Vector3 TailTip(PetRecipe pet)
        {
            switch (pet.Species)
            {
                case PetSpecies.Bunny: return new Vector3(0f, 0.02f, -0.15f);
                case PetSpecies.Cat: return Quaternion.Euler(-25f, 0f, 0f) * new Vector3(0f, 0.42f, 0f);
                default: return Quaternion.Euler(pet.Spots ? -50f : -35f, 0f, 0f) * new Vector3(0f, 0.26f, 0f);
            }
        }

        /// <summary>Pepper's coral spots, soft-edged, at fixed places on the unit sphere of a part.</summary>
        private static readonly Vector3[] SpotDirections =
        {
            new Vector3(0.65f, 0.55f, -0.5f), new Vector3(-0.55f, 0.6f, -0.2f), new Vector3(0.2f, 0.75f, 0.6f),
            new Vector3(-0.7f, -0.1f, 0.7f), new Vector3(0.8f, -0.2f, 0.2f)
        };

        private static Color Spot(PetRecipe pet, Vector3 unit, Color baseColor)
        {
            if (!pet.Spots)
            {
                return baseColor;
            }

            float amount = 0f;
            foreach (Vector3 spot in SpotDirections)
            {
                amount = Mathf.Max(amount, P.Smooth(0.88f, 0.9f, Vector3.Dot(unit, spot.normalized)));
            }

            return Color.Lerp(baseColor, pet.Accent, amount);
        }
    }
}
