using System;

namespace RealityStrike.Domain
{
    public enum BodyPart
    {
        None = 0,
        Head = 1,
        Torso = 2,
        Pelvis = 3,
        LeftArm = 4,
        RightArm = 5,
        LeftHand = 6,
        RightHand = 7,
        LeftLeg = 8,
        RightLeg = 9
    }

    public readonly struct BodyZoneBox
    {
        public readonly BodyPart Part;
        public readonly string Label;
        public readonly float CenterX;
        public readonly float CenterY;
        public readonly float SizeX;
        public readonly float SizeY;
        public readonly float SizeZ;
        public readonly int Damage;

        public BodyZoneBox(BodyPart part, string label, float cx, float cy, float sx, float sy, float sz, int damage)
        {
            Part = part;
            Label = label;
            CenterX = cx;
            CenterY = cy;
            SizeX = sx;
            SizeY = sy;
            SizeZ = sz;
            Damage = damage;
        }

        public bool ContainsXY(float x, float y)
        {
            float hx = SizeX * 0.5f;
            float hy = SizeY * 0.5f;
            return x >= CenterX - hx && x <= CenterX + hx && y >= CenterY - hy && y <= CenterY + hy;
        }
    }

    // Single source of truth for invisible body-part hitbox boxes used by both
    // client BoxCollider rigs and host-authoritative damage evaluation.
    // Coordinates are in rival local meters centered at upper chest / shoulder line:
    // +X = right side facing rival, +Y = up. Full standing height ~1.75 m.
    public static class BodyHitbox
    {
        public const float MetersRange = 1.0f; // encoded range [-1.0m, +1.0m] -> [0, 1000]

        public static readonly BodyZoneBox[] Zones =
        {
            new BodyZoneBox(BodyPart.Head,      "HEAD",    0.00f,  0.47f, 0.26f, 0.28f, 0.26f, 40),
            new BodyZoneBox(BodyPart.Torso,     "BODY",    0.00f,  0.06f, 0.38f, 0.44f, 0.28f, 25),
            new BodyZoneBox(BodyPart.Pelvis,    "STOMACH", 0.00f, -0.25f, 0.34f, 0.20f, 0.26f, 20),
            new BodyZoneBox(BodyPart.LeftArm,   "L ARM",  -0.31f,  0.04f, 0.20f, 0.44f, 0.22f, 10),
            new BodyZoneBox(BodyPart.RightArm,  "R ARM",   0.31f,  0.04f, 0.20f, 0.44f, 0.22f, 10),
            new BodyZoneBox(BodyPart.LeftHand,  "L HAND", -0.42f, -0.24f, 0.16f, 0.20f, 0.18f, 10),
            new BodyZoneBox(BodyPart.RightHand, "R HAND",  0.42f, -0.24f, 0.16f, 0.20f, 0.18f, 10),
            new BodyZoneBox(BodyPart.LeftLeg,   "L LEG",  -0.12f, -0.68f, 0.18f, 0.68f, 0.22f, 12),
            new BodyZoneBox(BodyPart.RightLeg,  "R LEG",   0.12f, -0.68f, 0.18f, 0.68f, 0.22f, 12)
        };

        public static int EncodeMeters(float localMeters)
        {
            float clamped = localMeters < -MetersRange ? -MetersRange : (localMeters > MetersRange ? MetersRange : localMeters);
            int encoded = (int)Math.Round(500.0 + clamped * 500.0);
            if (encoded < 0) return 0;
            if (encoded > 1000) return 1000;
            return encoded;
        }

        public static float DecodeMeters(int encoded)
        {
            return (encoded - 500) / 500.0f;
        }

        public static bool EvaluateMeters(float localX, float localY, out BodyPart part, out int damage, out string label)
        {
            // Priority order in Zones checks Head -> Torso -> Pelvis -> Arms -> Hands -> Legs.
            for (int i = 0; i < Zones.Length; i++)
            {
                if (Zones[i].ContainsXY(localX, localY))
                {
                    part = Zones[i].Part;
                    damage = Zones[i].Damage;
                    label = Zones[i].Label;
                    return true;
                }
            }
            part = BodyPart.None;
            damage = 0;
            label = "MISS";
            return false;
        }

        public static bool EvaluateNormalized(int encodedX, int encodedY, out BodyPart part, out int damage, out string label)
        {
            if (encodedX < 0 || encodedX > 1000 || encodedY < 0 || encodedY > 1000)
            {
                part = BodyPart.None;
                damage = 0;
                label = "MISS";
                return false;
            }
            return EvaluateMeters(DecodeMeters(encodedX), DecodeMeters(encodedY), out part, out damage, out label);
        }

        public static int DamageFor(BodyPart part)
        {
            for (int i = 0; i < Zones.Length; i++)
                if (Zones[i].Part == part) return Zones[i].Damage;
            return 0;
        }

        public static string LabelFor(BodyPart part)
        {
            for (int i = 0; i < Zones.Length; i++)
                if (Zones[i].Part == part) return Zones[i].Label;
            return "MISS";
        }
    }
}
