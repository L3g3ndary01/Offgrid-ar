using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// Builds original placeholder 3D models from Unity primitives. Every weapon style, drone type and
    /// equipment item has its own silhouette and colours. These are functional placeholders: replace with
    /// authored models later without touching gameplay code.
    /// </summary>
    public static class ProceduralModels
    {
        private static readonly Color GunMetal = new Color(0.16f, 0.18f, 0.21f, 1f);
        private static readonly Color DarkMetal = new Color(0.09f, 0.10f, 0.12f, 1f);
        private static readonly Color EnergyBlue = new Color(0.18f, 0.82f, 1f, 1f);
        private static readonly Color EnergyOrange = new Color(1f, 0.48f, 0.1f, 1f);
        private static readonly Color EnergyGold = new Color(0.85f, 0.64f, 0.25f, 1f);
        private static readonly Color EnergyRed = new Color(1f, 0.23f, 0.3f, 1f);

        public static Transform CreatePart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            return go.transform;
        }

        // ------------------------------------------------------------------ weapons

        /// <summary>Builds a first-person weapon view model. Designed for camera-local placement around (0.2, -0.18, 0.5).</summary>
        public static GameObject BuildWeapon(WeaponDef def, Transform parent)
        {
            var root = new GameObject("WeaponModel_" + (def != null ? def.Id : "none"));
            root.transform.SetParent(parent, false);
            Color bodyColor = MaterialFactory.ParseHex(def != null ? def.PrimaryColorHex : "", GunMetal);
            Color accentColor = MaterialFactory.ParseHex(def != null ? def.AccentColorHex : "", EnergyBlue);
            Material body = MaterialFactory.Lit(bodyColor);
            Material dark = MaterialFactory.Lit(DarkMetal);
            Material accent = MaterialFactory.Lit(accentColor, 2.2f);
            Material glow = MaterialFactory.Unlit(MaterialFactory.WithAlpha(accentColor, 0.85f), true);
            Transform t = root.transform;
            string style = def != null ? def.ModelStyle : "pistol_compact";

            // Base position: right hand, slightly below the sight line.
            var holder = new GameObject("Holder").transform;
            holder.SetParent(t, false);
            holder.localPosition = new Vector3(0.20f, -0.19f, 0.46f);
            t = holder;

            switch (style)
            {
                case "pistol_compact":
                    CreatePart(PrimitiveType.Cube, "Slide", t, new Vector3(0, 0.02f, 0.05f), new Vector3(0.045f, 0.055f, 0.22f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.02f, 0.19f), new Vector3(0.022f, 0.05f, 0.022f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.075f, -0.045f), new Vector3(0.042f, 0.13f, 0.06f), new Vector3(-14, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Sight", t, new Vector3(0, 0.055f, 0.12f), new Vector3(0.012f, 0.016f, 0.03f), Vector3.zero, accent);
                    break;

                case "pistol_heavy":
                    CreatePart(PrimitiveType.Cube, "Slide", t, new Vector3(0, 0.025f, 0.08f), new Vector3(0.06f, 0.075f, 0.32f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.03f, 0.26f), new Vector3(0.034f, 0.05f, 0.034f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.09f, -0.07f), new Vector3(0.055f, 0.15f, 0.075f), new Vector3(-16, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Rail", t, new Vector3(0, 0.07f, 0.12f), new Vector3(0.02f, 0.02f, 0.24f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "MuzzleBrake", t, new Vector3(0, 0.03f, 0.31f), new Vector3(0.05f, 0.05f, 0.04f), Vector3.zero, accent);
                    break;

                case "pistol_energy":
                    CreatePart(PrimitiveType.Cube, "Body", t, new Vector3(0, 0.025f, 0.06f), new Vector3(0.05f, 0.07f, 0.28f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "Coil", t, new Vector3(0, 0.065f, 0.08f), new Vector3(0.03f, 0.1f, 0.03f), new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cylinder, "Emitter", t, new Vector3(0, 0.03f, 0.23f), new Vector3(0.038f, 0.025f, 0.038f), new Vector3(90, 0, 0), accent);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.075f, -0.05f), new Vector3(0.045f, 0.13f, 0.06f), new Vector3(-12, 0, 0), dark);
                    break;

                case "ar_modular":
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.01f, 0.04f), new Vector3(0.055f, 0.085f, 0.34f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cube, "Handguard", t, new Vector3(0, 0.015f, 0.31f), new Vector3(0.05f, 0.06f, 0.26f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.02f, 0.5f), new Vector3(0.018f, 0.09f, 0.018f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.005f, -0.22f), new Vector3(0.045f, 0.085f, 0.2f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Magazine", t, new Vector3(0, -0.095f, 0.06f), new Vector3(0.036f, 0.16f, 0.07f), new Vector3(10, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.08f, -0.07f), new Vector3(0.04f, 0.12f, 0.055f), new Vector3(-18, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Sight", t, new Vector3(0, 0.075f, 0.06f), new Vector3(0.025f, 0.035f, 0.07f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "RailGlow", t, new Vector3(0.03f, 0.025f, 0.18f), new Vector3(0.006f, 0.02f, 0.3f), Vector3.zero, accent);
                    break;

                case "ar_classic":
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.012f, 0.02f), new Vector3(0.06f, 0.085f, 0.36f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cube, "Handguard", t, new Vector3(0, 0.02f, 0.3f), new Vector3(0.055f, 0.065f, 0.24f), new Vector3(0, 0, 0), dark);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.025f, 0.5f), new Vector3(0.02f, 0.1f, 0.02f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.03f, -0.24f), new Vector3(0.05f, 0.11f, 0.22f), new Vector3(-8, 0, 0), body);
                    CreatePart(PrimitiveType.Cube, "Magazine", t, new Vector3(0, -0.11f, 0.1f), new Vector3(0.04f, 0.2f, 0.07f), new Vector3(24, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.085f, -0.08f), new Vector3(0.042f, 0.125f, 0.055f), new Vector3(-20, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "FrontSight", t, new Vector3(0, 0.08f, 0.4f), new Vector3(0.014f, 0.05f, 0.02f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "Muzzle", t, new Vector3(0, 0.025f, 0.58f), new Vector3(0.035f, 0.035f, 0.05f), Vector3.zero, accent);
                    break;

                case "ar_heavy":
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.012f, 0.04f), new Vector3(0.062f, 0.1f, 0.38f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cube, "Handguard", t, new Vector3(0, 0.02f, 0.32f), new Vector3(0.056f, 0.07f, 0.28f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.025f, 0.54f), new Vector3(0.021f, 0.1f, 0.021f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.005f, -0.23f), new Vector3(0.05f, 0.1f, 0.18f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Magazine", t, new Vector3(0, -0.1f, 0.07f), new Vector3(0.04f, 0.17f, 0.075f), new Vector3(8, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.085f, -0.07f), new Vector3(0.042f, 0.125f, 0.055f), new Vector3(-18, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Optic", t, new Vector3(0, 0.085f, 0.06f), new Vector3(0.035f, 0.045f, 0.14f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "OpticGlow", t, new Vector3(0, 0.088f, 0.135f), new Vector3(0.025f, 0.025f, 0.01f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "SidePanel", t, new Vector3(0.034f, 0.02f, 0.18f), new Vector3(0.008f, 0.05f, 0.26f), Vector3.zero, accent);
                    break;

                case "ar_plasma":
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.015f, 0.03f), new Vector3(0.066f, 0.105f, 0.34f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "CoilTop", t, new Vector3(0, 0.085f, 0.16f), new Vector3(0.032f, 0.16f, 0.032f), new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cylinder, "CoilLow", t, new Vector3(0, -0.04f, 0.24f), new Vector3(0.03f, 0.14f, 0.03f), new Vector3(90, 0, 0), accent);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.03f, 0.5f), new Vector3(0.026f, 0.12f, 0.026f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Cell", t, new Vector3(0, -0.075f, 0.05f), new Vector3(0.05f, 0.11f, 0.16f), Vector3.zero, glow);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, 0f, -0.22f), new Vector3(0.046f, 0.09f, 0.2f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.085f, -0.07f), new Vector3(0.042f, 0.12f, 0.055f), new Vector3(-16, 0, 0), dark);
                    CreatePart(PrimitiveType.Cylinder, "Muzzle", t, new Vector3(0, 0.03f, 0.62f), new Vector3(0.04f, 0.03f, 0.04f), new Vector3(90, 0, 0), glow);
                    break;

                case "shotgun_pump":
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.035f, 0.36f), new Vector3(0.03f, 0.36f, 0.03f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cylinder, "Tube", t, new Vector3(0, -0.012f, 0.32f), new Vector3(0.026f, 0.3f, 0.026f), new Vector3(90, 0, 0), body);
                    CreatePart(PrimitiveType.Cube, "Pump", t, new Vector3(0, -0.012f, 0.3f), new Vector3(0.06f, 0.06f, 0.17f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.02f, 0.02f), new Vector3(0.055f, 0.09f, 0.26f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.03f, -0.24f), new Vector3(0.05f, 0.12f, 0.26f), new Vector3(-6, 0, 0), body);
                    CreatePart(PrimitiveType.Cube, "Sight", t, new Vector3(0, 0.075f, 0.1f), new Vector3(0.016f, 0.022f, 0.03f), Vector3.zero, accent);
                    break;

                case "shotgun_energy":
                    CreatePart(PrimitiveType.Cube, "Body", t, new Vector3(0, 0.02f, 0.05f), new Vector3(0.07f, 0.1f, 0.42f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "EmitterWide", t, new Vector3(0, 0.03f, 0.4f), new Vector3(0.065f, 0.06f, 0.065f), new Vector3(90, 0, 0), accent);
                    CreatePart(PrimitiveType.Cylinder, "Core", t, new Vector3(0, 0.03f, 0.49f), new Vector3(0.045f, 0.02f, 0.045f), new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cube, "Rail", t, new Vector3(0, 0.08f, 0.12f), new Vector3(0.03f, 0.022f, 0.24f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "Cell", t, new Vector3(0, -0.07f, 0.02f), new Vector3(0.055f, 0.1f, 0.16f), Vector3.zero, glow);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.01f, -0.24f), new Vector3(0.05f, 0.1f, 0.22f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.085f, -0.09f), new Vector3(0.042f, 0.12f, 0.055f), new Vector3(-16, 0, 0), dark);
                    break;

                case "sniper_bolt":
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.01f, 0.02f), new Vector3(0.05f, 0.08f, 0.34f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.02f, 0.46f), new Vector3(0.016f, 0.3f, 0.016f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cylinder, "Scope", t, new Vector3(0, 0.095f, 0.08f), new Vector3(0.03f, 0.16f, 0.03f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cylinder, "ScopeLens", t, new Vector3(0, 0.095f, 0.25f), new Vector3(0.034f, 0.008f, 0.034f), new Vector3(90, 0, 0), accent);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.035f, -0.24f), new Vector3(0.05f, 0.13f, 0.26f), new Vector3(-5, 0, 0), body);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.085f, -0.08f), new Vector3(0.042f, 0.12f, 0.055f), new Vector3(-15, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Magazine", t, new Vector3(0, -0.065f, 0.06f), new Vector3(0.036f, 0.09f, 0.08f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cylinder, "Bolt", t, new Vector3(0.045f, 0.03f, -0.03f), new Vector3(0.012f, 0.04f, 0.012f), new Vector3(0, 0, 90), accent);
                    CreatePart(PrimitiveType.Cube, "MuzzleBrake", t, new Vector3(0, 0.02f, 0.77f), new Vector3(0.035f, 0.035f, 0.06f), Vector3.zero, accent);
                    break;

                case "sniper_energy":
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.01f, 0.02f), new Vector3(0.058f, 0.085f, 0.4f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cube, "RailTop", t, new Vector3(0, 0.056f, 0.42f), new Vector3(0.022f, 0.022f, 0.5f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "RailBottom", t, new Vector3(0, -0.036f, 0.42f), new Vector3(0.022f, 0.022f, 0.5f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "RailGlow", t, new Vector3(0, 0.01f, 0.44f), new Vector3(0.012f, 0.012f, 0.46f), Vector3.zero, glow);
                    CreatePart(PrimitiveType.Cylinder, "Scope", t, new Vector3(0, 0.1f, 0.08f), new Vector3(0.03f, 0.18f, 0.03f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cylinder, "ScopeLens", t, new Vector3(0, 0.1f, 0.27f), new Vector3(0.034f, 0.008f, 0.034f), new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.02f, -0.25f), new Vector3(0.05f, 0.11f, 0.24f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.085f, -0.08f), new Vector3(0.042f, 0.12f, 0.055f), new Vector3(-15, 0, 0), dark);
                    break;

                case "heavy_rotary":
                    CreatePart(PrimitiveType.Cube, "Receiver", t, new Vector3(0, 0.015f, 0.02f), new Vector3(0.095f, 0.115f, 0.4f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "BarrelHub", t, new Vector3(0, 0.03f, 0.43f), new Vector3(0.075f, 0.09f, 0.075f), new Vector3(90, 0, 0), dark);
                    var spin = new GameObject("Spin").transform;
                    spin.SetParent(t, false);
                    spin.localPosition = new Vector3(0, 0.03f, 0.56f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI * 2f / 6f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * 0.045f, Mathf.Sin(a) * 0.045f, 0f);
                        CreatePart(PrimitiveType.Cylinder, "Barrel" + i, spin, p, new Vector3(0.02f, 0.22f, 0.02f), new Vector3(90, 0, 0), dark);
                    }
                    CreatePart(PrimitiveType.Cube, "AmmoBox", t, new Vector3(-0.085f, -0.055f, 0.0f), new Vector3(0.075f, 0.15f, 0.2f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "AmmoGlow", t, new Vector3(-0.124f, -0.02f, 0.0f), new Vector3(0.008f, 0.06f, 0.14f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.01f, -0.25f), new Vector3(0.06f, 0.1f, 0.2f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.095f, -0.08f), new Vector3(0.045f, 0.13f, 0.06f), new Vector3(-16, 0, 0), dark);
                    CreatePart(PrimitiveType.Cube, "Handle", t, new Vector3(0.07f, 0.045f, 0.16f), new Vector3(0.02f, 0.02f, 0.12f), Vector3.zero, accent);
                    break;

                case "heavy_plasma":
                    CreatePart(PrimitiveType.Cube, "Body", t, new Vector3(0, 0.02f, 0.04f), new Vector3(0.11f, 0.14f, 0.44f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cylinder, "Chamber", t, new Vector3(0, 0.11f, 0.08f), new Vector3(0.06f, 0.14f, 0.06f), new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cylinder, "Barrel", t, new Vector3(0, 0.04f, 0.46f), new Vector3(0.05f, 0.16f, 0.05f), new Vector3(90, 0, 0), dark);
                    CreatePart(PrimitiveType.Cylinder, "MuzzleRing", t, new Vector3(0, 0.04f, 0.6f), new Vector3(0.075f, 0.03f, 0.075f), new Vector3(90, 0, 0), accent);
                    CreatePart(PrimitiveType.Cylinder, "MuzzleCore", t, new Vector3(0, 0.04f, 0.62f), new Vector3(0.04f, 0.012f, 0.04f), new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cube, "Cell", t, new Vector3(0.075f, -0.02f, 0.0f), new Vector3(0.045f, 0.12f, 0.18f), Vector3.zero, glow);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.01f, -0.25f), new Vector3(0.07f, 0.12f, 0.2f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.1f, -0.07f), new Vector3(0.05f, 0.13f, 0.06f), new Vector3(-14, 0, 0), dark);
                    break;

                case "heavy_elite":
                default:
                    CreatePart(PrimitiveType.Cube, "Spine", t, new Vector3(0, 0.02f, 0.04f), new Vector3(0.085f, 0.11f, 0.5f), Vector3.zero, body);
                    CreatePart(PrimitiveType.Cube, "RailL", t, new Vector3(-0.055f, 0.02f, 0.36f), new Vector3(0.018f, 0.07f, 0.44f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "RailR", t, new Vector3(0.055f, 0.02f, 0.36f), new Vector3(0.018f, 0.07f, 0.44f), Vector3.zero, accent);
                    CreatePart(PrimitiveType.Cube, "CoreGlow", t, new Vector3(0, 0.085f, 0.1f), new Vector3(0.04f, 0.02f, 0.34f), Vector3.zero, glow);
                    CreatePart(PrimitiveType.Cylinder, "Emitter", t, new Vector3(0, 0.02f, 0.62f), new Vector3(0.05f, 0.03f, 0.05f), new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cube, "FinL", t, new Vector3(-0.1f, 0.05f, -0.02f), new Vector3(0.07f, 0.02f, 0.2f), new Vector3(0, 0, 18), accent);
                    CreatePart(PrimitiveType.Cube, "FinR", t, new Vector3(0.1f, 0.05f, -0.02f), new Vector3(0.07f, 0.02f, 0.2f), new Vector3(0, 0, -18), accent);
                    CreatePart(PrimitiveType.Cube, "Stock", t, new Vector3(0, -0.01f, -0.27f), new Vector3(0.06f, 0.11f, 0.2f), Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "Grip", t, new Vector3(0, -0.095f, -0.08f), new Vector3(0.045f, 0.13f, 0.06f), new Vector3(-16, 0, 0), dark);
                    break;
            }

            // Muzzle marker used for tracers, flashes and grenade origin.
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(holder, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.03f, 0.7f);
            return root;
        }

        /// <summary>Depth-first search for a named child transform.</summary>
        public static Transform FindChild(Transform root, string childName)
        {
            if (root == null) return null;
            if (root.name == childName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChild(root.GetChild(i), childName);
                if (found != null) return found;
            }
            return null;
        }

        // ------------------------------------------------------------------ enemies

        public static GameObject BuildEnemy(EnemyDef def, Transform parent)
        {
            float s = def != null ? def.ModelScale : 0.8f;
            Color accent = MaterialFactory.ParseHex(def != null ? def.ColorHex : "", EnergyBlue);
            Material shell = MaterialFactory.Lit(GunMetal);
            Material dark = MaterialFactory.Lit(DarkMetal);
            Material glow = MaterialFactory.Lit(accent, 2.6f);
            Material eye = MaterialFactory.Unlit(accent);

            var root = new GameObject("EnemyModel");
            root.transform.SetParent(parent, false);
            Transform t = root.transform;
            EnemyType type = def != null ? def.Type : EnemyType.ScoutDrone;

            switch (type)
            {
                case EnemyType.ScoutDrone:
                    CreatePart(PrimitiveType.Sphere, "Body", t, Vector3.zero, new Vector3(0.42f, 0.34f, 0.5f) * s, Vector3.zero, shell);
                    CreatePart(PrimitiveType.Sphere, "Eye", t, new Vector3(0, 0, 0.22f * s), new Vector3(0.2f, 0.2f, 0.14f) * s, Vector3.zero, eye);
                    CreatePart(PrimitiveType.Cube, "WingL", t, new Vector3(-0.32f * s, 0.04f * s, -0.02f * s), new Vector3(0.3f, 0.03f, 0.2f) * s, new Vector3(0, 0, -18), glow);
                    CreatePart(PrimitiveType.Cube, "WingR", t, new Vector3(0.32f * s, 0.04f * s, -0.02f * s), new Vector3(0.3f, 0.03f, 0.2f) * s, new Vector3(0, 0, 18), glow);
                    CreatePart(PrimitiveType.Cylinder, "Thruster", t, new Vector3(0, -0.2f * s, -0.05f * s), new Vector3(0.12f, 0.08f, 0.12f) * s, Vector3.zero, dark);
                    break;
                case EnemyType.CombatDrone:
                    CreatePart(PrimitiveType.Sphere, "Body", t, Vector3.zero, new Vector3(0.56f, 0.46f, 0.6f) * s, Vector3.zero, shell);
                    CreatePart(PrimitiveType.Sphere, "Eye", t, new Vector3(0, 0.02f * s, 0.27f * s), new Vector3(0.26f, 0.2f, 0.16f) * s, Vector3.zero, eye);
                    CreatePart(PrimitiveType.Cube, "ArmL", t, new Vector3(-0.4f * s, 0, 0), new Vector3(0.3f, 0.06f, 0.14f) * s, Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "ArmR", t, new Vector3(0.4f * s, 0, 0), new Vector3(0.3f, 0.06f, 0.14f) * s, Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cylinder, "GunL", t, new Vector3(-0.42f * s, -0.08f * s, 0.14f * s), new Vector3(0.07f, 0.14f, 0.07f) * s, new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cylinder, "GunR", t, new Vector3(0.42f * s, -0.08f * s, 0.14f * s), new Vector3(0.07f, 0.14f, 0.07f) * s, new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cube, "Fin", t, new Vector3(0, 0.3f * s, -0.1f * s), new Vector3(0.05f, 0.22f, 0.24f) * s, new Vector3(-20, 0, 0), dark);
                    break;
                case EnemyType.HeavyDrone:
                    CreatePart(PrimitiveType.Cube, "Hull", t, Vector3.zero, new Vector3(0.86f, 0.62f, 0.86f) * s, Vector3.zero, shell);
                    CreatePart(PrimitiveType.Cube, "ArmorTop", t, new Vector3(0, 0.36f * s, 0), new Vector3(0.66f, 0.14f, 0.66f) * s, Vector3.zero, dark);
                    CreatePart(PrimitiveType.Sphere, "Eye", t, new Vector3(0, 0.02f * s, 0.42f * s), new Vector3(0.42f, 0.2f, 0.16f) * s, Vector3.zero, eye);
                    CreatePart(PrimitiveType.Cylinder, "CannonL", t, new Vector3(-0.28f * s, -0.1f * s, 0.46f * s), new Vector3(0.14f, 0.26f, 0.14f) * s, new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cylinder, "CannonR", t, new Vector3(0.28f * s, -0.1f * s, 0.46f * s), new Vector3(0.14f, 0.26f, 0.14f) * s, new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cube, "PlateL", t, new Vector3(-0.46f * s, 0, 0), new Vector3(0.08f, 0.5f, 0.6f) * s, Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cube, "PlateR", t, new Vector3(0.46f * s, 0, 0), new Vector3(0.08f, 0.5f, 0.6f) * s, Vector3.zero, dark);
                    break;
                case EnemyType.ZombieWalker:
                case EnemyType.ZombieRunner:
                case EnemyType.ZombieBrute:
                case EnemyType.ZombieSpitter:
                    BuildZombie(t, type, s, accent);
                    break;
                default:
                    CreatePart(PrimitiveType.Sphere, "Body", t, Vector3.zero, new Vector3(0.7f, 0.56f, 0.74f) * s, Vector3.zero, dark);
                    CreatePart(PrimitiveType.Cylinder, "Ring", t, Vector3.zero, new Vector3(0.72f, 0.045f, 0.72f) * s, new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Sphere, "Eye", t, new Vector3(0, 0, 0.34f * s), new Vector3(0.3f, 0.22f, 0.16f) * s, Vector3.zero, eye);
                    CreatePart(PrimitiveType.Cube, "ProngL", t, new Vector3(-0.5f * s, 0.05f * s, 0.1f * s), new Vector3(0.36f, 0.07f, 0.12f) * s, new Vector3(0, 0, 14), shell);
                    CreatePart(PrimitiveType.Cube, "ProngR", t, new Vector3(0.5f * s, 0.05f * s, 0.1f * s), new Vector3(0.36f, 0.07f, 0.12f) * s, new Vector3(0, 0, -14), shell);
                    CreatePart(PrimitiveType.Cylinder, "EmitterL", t, new Vector3(-0.66f * s, 0.08f * s, 0.16f * s), new Vector3(0.09f, 0.12f, 0.09f) * s, new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cylinder, "EmitterR", t, new Vector3(0.66f * s, 0.08f * s, 0.16f * s), new Vector3(0.09f, 0.12f, 0.09f) * s, new Vector3(90, 0, 0), glow);
                    CreatePart(PrimitiveType.Cube, "Crest", t, new Vector3(0, 0.34f * s, -0.04f * s), new Vector3(0.08f, 0.2f, 0.36f) * s, Vector3.zero, glow);
                    break;
            }

            // Health bar: dark background + green fill (scaled by EnemyController).
            float barWidth = 0.7f * s;
            float barY = 0.62f * s + 0.22f;
            CreatePart(PrimitiveType.Cube, "HealthBg", t, new Vector3(0, barY, 0), new Vector3(barWidth + 0.03f, 0.055f, 0.02f), Vector3.zero, MaterialFactory.Unlit(new Color(0.03f, 0.04f, 0.06f, 0.85f)));
            Material fillMat = MaterialFactory.UnlitInstance(new Color(0.24f, 0.86f, 0.52f, 1f));
            Transform fill = CreatePart(PrimitiveType.Cube, "HealthFill", t, new Vector3(0, barY, -0.012f), new Vector3(barWidth, 0.038f, 0.02f), Vector3.zero, fillMat);
            return root;
        }

        /// <summary>
        /// Humanoid zombie built from primitives. The model root is at torso height, so the legs go below the root
        /// and the feet stand on the floor when the enemy root is at its HoverHeight.
        /// </summary>
        private static void BuildZombie(Transform t, EnemyType type, float s, Color accent)
        {
            Material skin = MaterialFactory.Lit(new Color(0.36f, 0.47f, 0.32f, 1f));
            Material cloth = MaterialFactory.Lit(new Color(0.17f, 0.2f, 0.23f, 1f));
            Material glow = MaterialFactory.Lit(accent, 2.6f);
            Material eye = MaterialFactory.Unlit(accent);
            bool brute = type == EnemyType.ZombieBrute;
            bool runner = type == EnemyType.ZombieRunner;
            bool spitter = type == EnemyType.ZombieSpitter;
            float w = brute ? 1.25f : (runner ? 0.86f : 1f);

            // Legs: feet reach the floor about 0.95 * s below the root. Runner legs are in a stride.
            CreatePart(PrimitiveType.Cube, "LegL", t, new Vector3(-0.13f * w * s, -0.47f * s, runner ? 0.14f * s : 0f), new Vector3(0.17f * w, 0.94f, 0.2f) * s, new Vector3(runner ? -16f : 0f, 0f, 0f), cloth);
            CreatePart(PrimitiveType.Cube, "LegR", t, new Vector3(0.13f * w * s, -0.47f * s, runner ? -0.14f * s : 0f), new Vector3(0.17f * w, 0.94f, 0.2f) * s, new Vector3(runner ? 16f : 0f, 0f, 0f), cloth);

            // Torso with a torn shirt and bare shoulders.
            CreatePart(PrimitiveType.Cube, "Torso", t, new Vector3(0f, 0.02f * s, 0f), new Vector3(0.52f * w, 0.64f, 0.32f) * s, new Vector3(runner ? 12f : 0f, 0f, brute ? 5f : 0f), cloth);
            CreatePart(PrimitiveType.Cube, "Tear", t, new Vector3(0f, 0.14f * s, 0.17f * s), new Vector3(0.34f * w, 0.26f, 0.04f) * s, new Vector3(0f, 0f, brute ? 12f : 145f), skin);
            CreatePart(PrimitiveType.Cube, "ShoulderL", t, new Vector3(-0.3f * w * s, 0.28f * s, 0f), new Vector3(0.16f * w, 0.18f, 0.24f) * s, Vector3.zero, skin);
            CreatePart(PrimitiveType.Cube, "ShoulderR", t, new Vector3(0.3f * w * s, 0.28f * s, 0f), new Vector3(0.16f * w, 0.18f, 0.24f) * s, Vector3.zero, skin);

            // Head, jaw and glowing eyes.
            float headY = (brute ? 0.5f : 0.56f) * s;
            CreatePart(PrimitiveType.Sphere, "Head", t, new Vector3(0f, headY, 0.03f * s), new Vector3(0.32f, 0.34f, 0.32f) * s, Vector3.zero, skin);
            CreatePart(PrimitiveType.Cube, "Jaw", t, new Vector3(0f, headY - 0.12f * s, 0.13f * s), new Vector3(0.2f, 0.1f, 0.12f) * s, new Vector3(8f, 0f, 0f), cloth);
            CreatePart(PrimitiveType.Sphere, "EyeL", t, new Vector3(-0.07f * s, headY + 0.03f * s, 0.17f * s), new Vector3(0.06f, 0.05f, 0.04f) * s, Vector3.zero, eye);
            CreatePart(PrimitiveType.Sphere, "EyeR", t, new Vector3(0.07f * s, headY + 0.03f * s, 0.17f * s), new Vector3(0.06f, 0.05f, 0.04f) * s, Vector3.zero, eye);

            if (spitter)
            {
                // Bloated acid belly, glowing sac on the back and short arms.
                CreatePart(PrimitiveType.Sphere, "Belly", t, new Vector3(0f, -0.04f * s, 0.16f * s), new Vector3(0.52f, 0.5f, 0.46f) * s, Vector3.zero, glow);
                CreatePart(PrimitiveType.Sphere, "Sac", t, new Vector3(0f, 0.4f * s, -0.14f * s), new Vector3(0.3f, 0.3f, 0.26f) * s, Vector3.zero, eye);
                CreatePart(PrimitiveType.Cube, "ArmL", t, new Vector3(-0.3f * w * s, 0.02f * s, 0.12f * s), new Vector3(0.11f, 0.11f, 0.44f) * s, new Vector3(0f, -18f, 0f), skin);
                CreatePart(PrimitiveType.Cube, "ArmR", t, new Vector3(0.3f * w * s, 0.02f * s, 0.12f * s), new Vector3(0.11f, 0.11f, 0.44f) * s, new Vector3(0f, 18f, 0f), skin);
            }
            else
            {
                // Arms stretched forward to grab the players.
                float armLen = brute ? 0.82f : 0.74f;
                float armReach = brute ? 0.34f : 0.3f;
                float armTilt = brute ? 4f : (runner ? 10f : 0f);
                CreatePart(PrimitiveType.Cube, "ArmL", t, new Vector3(-0.33f * w * s, 0.14f * s, armReach * s), new Vector3(0.13f * w, 0.13f, armLen) * s, new Vector3(armTilt, -6f, 0f), skin);
                CreatePart(PrimitiveType.Cube, "ArmR", t, new Vector3(0.33f * w * s, 0.14f * s, armReach * s), new Vector3(0.13f * w, 0.13f, armLen) * s, new Vector3(armTilt, 6f, 0f), skin);
                CreatePart(PrimitiveType.Cube, "HandL", t, new Vector3(-0.35f * w * s, 0.12f * s, (armReach + armLen * 0.5f) * s), new Vector3(0.16f * w, 0.16f, 0.14f) * s, Vector3.zero, glow);
                CreatePart(PrimitiveType.Cube, "HandR", t, new Vector3(0.35f * w * s, 0.12f * s, (armReach + armLen * 0.5f) * s), new Vector3(0.16f * w, 0.16f, 0.14f) * s, Vector3.zero, glow);
            }

            if (brute)
            {
                // Heavy shoulder pads and a back spike.
                CreatePart(PrimitiveType.Cube, "PadL", t, new Vector3(-0.36f * s, 0.34f * s, 0f), new Vector3(0.24f, 0.16f, 0.36f) * s, new Vector3(0f, 0f, -14f), glow);
                CreatePart(PrimitiveType.Cube, "PadR", t, new Vector3(0.36f * s, 0.34f * s, 0f), new Vector3(0.24f, 0.16f, 0.36f) * s, new Vector3(0f, 0f, 14f), glow);
                CreatePart(PrimitiveType.Cube, "Spike", t, new Vector3(0f, 0.26f * s, -0.24f * s), new Vector3(0.1f, 0.34f, 0.16f) * s, new Vector3(-24f, 0f, 0f), MaterialFactory.Lit(DarkMetal));
            }
            if (runner || brute)
            {
                // Glowing veins mark the stronger zombies.
                CreatePart(PrimitiveType.Cube, "VeinL", t, new Vector3(-0.2f * w * s, 0.08f * s, 0.165f * s), new Vector3(0.05f, 0.3f, 0.02f) * s, new Vector3(0f, 0f, 18f), glow);
                CreatePart(PrimitiveType.Cube, "VeinR", t, new Vector3(0.2f * w * s, 0.08f * s, 0.165f * s), new Vector3(0.05f, 0.3f, 0.02f) * s, new Vector3(0f, 0f, -18f), glow);
            }
        }

        // ------------------------------------------------------------------ equipment visuals

        public static GameObject BuildGrenadeVisual(EquipmentType type, Transform parent)
        {
            Color color;
            switch (type)
            {
                case EquipmentType.EmpGrenade: color = EnergyBlue; break;
                case EquipmentType.SmokeGrenade: color = new Color(0.65f, 0.72f, 0.82f, 1f); break;
                case EquipmentType.HealingDevice: color = new Color(0.24f, 0.9f, 0.52f, 1f); break;
                default: color = EnergyOrange; break;
            }
            var root = new GameObject("Grenade_" + type);
            root.transform.SetParent(parent, false);
            Transform t = root.transform;
            CreatePart(PrimitiveType.Sphere, "Body", t, Vector3.zero, new Vector3(0.11f, 0.14f, 0.11f), Vector3.zero, MaterialFactory.Lit(new Color(0.2f, 0.23f, 0.27f, 1f)));
            CreatePart(PrimitiveType.Cylinder, "Band", t, Vector3.zero, new Vector3(0.12f, 0.02f, 0.12f), Vector3.zero, MaterialFactory.Lit(color, 2.2f));
            CreatePart(PrimitiveType.Cylinder, "Cap", t, new Vector3(0, 0.085f, 0), new Vector3(0.045f, 0.03f, 0.045f), Vector3.zero, MaterialFactory.Lit(DarkMetal));
            return root;
        }

        public static GameObject BuildShieldVisual(float radius, Transform parent)
        {
            var root = new GameObject("EnergyShieldVisual");
            root.transform.SetParent(parent, false);
            Color c = new Color(0.2f, 0.62f, 1f, 0.28f);
            Material m = MaterialFactory.UnlitInstance(c, true);
            // Dome made of a squashed sphere plus a rim ring; colliders disabled by CreatePart.
            CreatePart(PrimitiveType.Sphere, "Dome", root.transform, Vector3.zero, new Vector3(radius * 2f, radius * 2f, radius * 0.45f), Vector3.zero, m);
            CreatePart(PrimitiveType.Cylinder, "Rim", root.transform, new Vector3(0, -radius * 0.92f, 0), new Vector3(radius * 2.15f, 0.02f, radius * 2.15f), Vector3.zero, MaterialFactory.Lit(EnergyBlue, 2.5f));
            return root;
        }

        public static GameObject BuildMineVisual(Transform parent)
        {
            var root = new GameObject("ProximityMineVisual");
            root.transform.SetParent(parent, false);
            Transform t = root.transform;
            CreatePart(PrimitiveType.Cylinder, "Base", t, Vector3.zero, new Vector3(0.34f, 0.03f, 0.34f), Vector3.zero, MaterialFactory.Lit(GunMetal));
            CreatePart(PrimitiveType.Cylinder, "Core", t, new Vector3(0, 0.05f, 0), new Vector3(0.16f, 0.02f, 0.16f), Vector3.zero, MaterialFactory.Lit(EnergyRed, 2.6f));
            Transform diode = CreatePart(PrimitiveType.Sphere, "Diode", t, new Vector3(0, 0.1f, 0), new Vector3(0.07f, 0.07f, 0.07f), Vector3.zero, MaterialFactory.Lit(EnergyOrange, 3f));
            return root;
        }

        public static GameObject BuildSmokeVisual(float radius, Transform parent)
        {
            var root = new GameObject("SmokeCloudVisual");
            root.transform.SetParent(parent, false);
            Color c = new Color(0.62f, 0.68f, 0.76f, 0.34f);
            Vector3[] offsets =
            {
                new Vector3(0, 0.6f, 0), new Vector3(radius * 0.5f, 0.9f, 0.2f), new Vector3(-radius * 0.5f, 0.8f, -0.2f),
                new Vector3(0.1f, 1.4f, radius * 0.4f), new Vector3(-0.15f, 1.5f, -radius * 0.4f), new Vector3(0, 1.9f, 0)
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                float d = radius * (1.15f - i * 0.06f);
                CreatePart(PrimitiveType.Sphere, "Puff" + i, root.transform, offsets[i], new Vector3(d, d, d), Vector3.zero, MaterialFactory.Unlit(c, true));
            }
            return root;
        }

        /// <summary>Vertical marker board that shows the alignment fiducial in the 3D world (lobby preview / host reference).</summary>
        public static GameObject BuildMarkerBoard(Transform parent, float sizeMeters)
        {
            var root = new GameObject("MarkerBoard");
            root.transform.SetParent(parent, false);
            Material m = MaterialFactory.Unlit(Color.white);
            m.mainTexture = ProceduralTextures.CreateMarkerTexture(512);
            CreatePart(PrimitiveType.Cube, "Board", root.transform, Vector3.zero, new Vector3(sizeMeters, sizeMeters, 0.01f), Vector3.zero, m);
            CreatePart(PrimitiveType.Cube, "Stand", root.transform, new Vector3(0, -sizeMeters * 0.5f - 0.06f, 0), new Vector3(sizeMeters * 0.7f, 0.1f, 0.18f), Vector3.zero, MaterialFactory.Lit(DarkMetal));
            return root;
        }
    }
}
