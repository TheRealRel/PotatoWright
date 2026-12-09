// Ropes and chains hanging between two points ("swags"). Research and decisions: project docs
// potatowright-plan.md and potatowright-swags-research.md.
//
// - Placing: click the first end (nothing is taken), aim at the second end, roll the mouse wheel to set the sag, click
//   again: the piece is placed at the first end and keeps the second end and the sag in its ZDO. Both ends snap to
//   other pieces' snap points (Shift: no snapping), as any piece does. Opening the build menu, choosing another piece or
//   walking far away drops the first end.
// - Looks: the rope is PotatoFarmer's hitching post rope (a round tube of three twisting strands with its pixel rope
//   texture on the game's piece shader), with a plainer tube at a distance. Chains are 3D links built here (the game's
//   cauldron_chain metal, tinted; black metal links have small spikes), with the game's flat chain at a distance (the
//   grappling hook's: a LineRenderer with GrapplingHookWire, tinted).
// - Built once from the ZDO, no physics, nothing updated per frame. Colliders are on the piece_nonsolid layer: the
//   hammer can aim at and remove them, and nothing collides with them.
// - The game's support check is off (m_noSupportWear false: a long span would always fail it) and nothing can rest on a
//   swag (m_supports false). Instead the owner checks every few seconds that both ends still touch something solid (the
//   game's support layers); when one doesn't twice running, the swag is removed and drops its materials, like a piece
//   that lost its support. The game's NoBuildingFall world setting stops that, as it stops the game's own collapse.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace PotatoWright
{
    internal static class SwagPieces
    {
        // Longest: 48 m (the user, 2026-11-07: "the chains/rope from Wright need to be longer by default (48m)"), or 64 m
        // with the server's setting ("a toggle to the longest possible while still retaining it's look"). A swag is one
        // object at its first end, and the game creates objects only in the zones near the player
        // (ZDOMan.FindSectorObjects): at the lowest simulation distance (SimulationDistance level 0: near 1, classic) the
        // player's zone and the ring round it. Zones are 64 m (ZoneSystem.c_ZoneSize), so up to 64 m a swag is always there
        // for a player at either end, whatever their setting; a longer one could vanish for them at its far end.
        internal const float MinLength = 0.5f, DefaultMax = 48f, LongestMax = 64f;
        internal static BepInEx.Configuration.ConfigEntry<bool> Longest;
        internal static float MaxLength => (Longest != null && Longest.Value) ? LongestMax : DefaultMax;

        // Gjallarbrú, the rope bridge (PotatoWright 1.2.0): a swag kind of its own, walked on. Shorter, and it sags less:
        // a steeper deck than about 30 degrees at its ends makes the player slide (the game's slope limit).
        internal const int Bridge = 4;
        internal const float BridgeMax = 32f, BridgeSagMax = 0.3f, BridgeSagStart = 0.08f;
        internal static float MaxFor(int kind) => kind == Bridge ? BridgeMax : kind == Lintel ? LintelMax : MaxLength;
        internal static float MinFor(int kind) => kind == Lintel ? LintelMin : MinLength;
        // The Valgrind lintel (the user, 2026-12-06: "The joints look odd. What about a drag style placement like the rope
        // bridge?"): one solid stone beam from one pillar's top to another's, any length, no section joints. A piece
        // under the game's own support rules (iron's, so it holds on wood too) (two pillars hold it up to about 13 m apart), so it is not Steady.
        internal const int Lintel = 5;
        internal const float LintelMax = 12f, LintelMin = 1f;
        internal static Material LintelStone;
        internal static Mesh PlankMesh;
        internal static Material PlankWood;

        internal static readonly Color[] FlatTint =
        {
            Color.white,
            new Color(1f, 1f, 1f, 1f),
            new Color(1.6f, 1.1f, 0.6f, 1f),
            new Color(0.55f, 0.6f, 0.55f, 1f),
        };

        internal static readonly Color[] LinkTint =
        {
            Color.white,
            new Color(0.52f, 0.52f, 0.52f, 1f),
            new Color(0.8f, 0.52f, 0.28f, 1f),
            new Color(0.2f, 0.22f, 0.2f, 1f),
        };

        internal static Material Rope, Wire, Links;
        internal static readonly Material[] FlatChain = new Material[4];
        internal static readonly Material[] LinkMetal = new Material[4];

        // PotatoFarmer's rope look (Post.RopeLook, 1.4.0): the game's piece shader (lit like the pieces) with a twisted-rope
        // texture drawn in pixels. One turn of the lay: u goes round the rope, v along it. Each of the three strands is a
        // light band with a dark groove on either side, following the same twist as the tube's shape, with fibres drawn as
        // lighter flecks.
        private static Material RopeLook()
        {
            Material template = PrefabManager.Cache.GetPrefab<Material>("ironchest");
            if (!template) return null;
            Material look = new Material(template) { name = "potatowright_rope" };
            const int w = 12, h = 12;
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "potatowright_rope_d" };
            Color light = new Color(0.82f, 0.7f, 0.48f);
            Color mid = new Color(0.66f, 0.54f, 0.35f);
            Color dark = new Color(0.36f, 0.27f, 0.17f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float lay = 3f * (x + 0.5f) / w - (y + 0.5f) / h;
                    float f = lay - Mathf.Floor(lay);
                    Color color = (f < 0.12f || f > 0.9f) ? dark : (f < 0.3f || f > 0.75f) ? mid : light;
                    if (color == light && (x * 7 + y * 3) % 5 == 0) color = Color.Lerp(light, Color.white, 0.25f);
                    texture.SetPixel(x, y, color);
                }
            }
            texture.Apply();
            look.SetTexture("_MainTex", texture);
            if (look.HasProperty("_Color")) look.SetColor("_Color", Color.white);
            Texture2D black = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            black.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f));
            black.Apply();
            if (look.HasProperty("_MetallicTex")) look.SetTexture("_MetallicTex", black);
            if (look.HasProperty("_MetallicGlossMap")) look.SetTexture("_MetallicGlossMap", black);
            if (look.HasProperty("_BumpMap")) look.SetTexture("_BumpMap", null);
            if (look.HasProperty("_Metallic")) look.SetFloat("_Metallic", 0f);
            return look;
        }

        internal static void Create()
        {
            if (!GUIManager.IsHeadless())
            {
                Rope = RopeLook();
                Wire = PrefabManager.Cache.GetPrefab<Material>("GrapplingHookWire");
                Links = PrefabManager.Cache.GetPrefab<Material>("cauldron_chain");
                if (!Rope || !Wire || !Links)
                {
                    UnityEngine.Debug.LogWarning(Plugin.Tag + " Rope/chain materials missing: cart_rope " + (bool)Rope + ", GrapplingHookWire " + (bool)Wire + ", cauldron_chain " + (bool)Links + ".");
                }
                // Black metal links take the metal colour of the game's black metal (the black metal chest's material).
                Material blackMetal = PrefabManager.Cache.GetPrefab<Material>("BlackMetalChest_mat");
                for (int k = 1; k < 4; k++)
                {
                    if (Wire)
                    {
                        FlatChain[k] = new Material(Wire) { name = "potatowright_flatchain_" + k };
                        if (FlatChain[k].HasProperty("_Color")) FlatChain[k].SetColor("_Color", FlatTint[k]);
                        // The line repeats its texture once per metre (LineTextureMode.Tile). The chain picture is
                        // square (two links), so it repeats once per line width: links keep their shape at any length.
                        if (FlatChain[k].HasProperty("_MainTex")) FlatChain[k].SetTextureScale("_MainTex", new Vector2(1f / Swag.ChainWidth, 1f));
                    }
                    if (Links)
                    {
                        LinkMetal[k] = new Material(Links) { name = "potatowright_links_" + k };
                        if (LinkMetal[k].HasProperty("_Color")) LinkMetal[k].SetColor("_Color", LinkTint[k]);
                        if (k == 3 && blackMetal && blackMetal.HasProperty("_MetalColor") && LinkMetal[k].HasProperty("_MetalColor"))
                        {
                            LinkMetal[k].SetColor("_MetalColor", blackMetal.GetColor("_MetalColor"));
                            Plugin.Debug("Black metal links: metal colour " + blackMetal.GetColor("_MetalColor") + " from BlackMetalChest_mat");
                        }
                    }
                }
            }
            GameObject pole = PrefabManager.Instance.GetPrefab("wood_pole2");
            Transform poleNew = pole ? pole.transform.Find("New") : null;
            PlankMesh = poleNew ? poleNew.GetComponent<MeshFilter>()?.sharedMesh : null;
            PlankWood = poleNew ? poleNew.GetComponent<MeshRenderer>()?.sharedMaterial : null;
            // Icons drawn in the game from the swags' own models (a coil of the rope, a short length of each chain in its own
            // metal); the borrowed item icons only if a drawing fails.
            Sprite chain = ItemIcon("Chain");
            Sprite rope = SwagIcons.Rope() ?? ItemIcon("LeatherScraps");
            Sprite iron = SwagIcons.Chain(1) ?? chain, bronze = SwagIcons.Chain(2) ?? chain, black = SwagIcons.Chain(3) ?? chain;
            // Saved in worlds: never rename.
            Add("PotatoWright_SwagRope", "piece_potatowright_swag_rope", 0, false, "wood_pole", "piece_workbench", "LeatherScraps", 2, rope);
            Add("PotatoWright_SwagChainIron", "piece_potatowright_swag_iron", 1, true, "iron_grate", "forge", "Iron", 1, iron);
            Add("PotatoWright_SwagChainBronze", "piece_potatowright_swag_bronze", 2, true, "iron_grate", "forge", "Bronze", 1, bronze);
            Add("PotatoWright_SwagChainBlackMetal", "piece_potatowright_swag_blackmetal", 3, true, "iron_grate", "forge", "BlackMetal", 1, black);
            // Saved in worlds: never rename.
            Add("PotatoWright_RopeBridge", "piece_potatowright_bridge", Bridge, false, "wood_floor", "piece_workbench", "Wood", 24, null,
                "piece_potatowright_bridge_description", "Building", new RequirementConfig("LeatherScraps", 8, 0, true));
            BridgeIcon();
        }

        // The rope bridge's build menu icon: a short span of the bridge itself, drawn like the other pieces' icons (the
        // user, 2026-12-04: "fix the building hammer icons").
        private static void BridgeIcon()
        {
            if (GUIManager.IsHeadless()) return;
            GameObject prefab = PrefabManager.Instance.GetPrefab("PotatoWright_RopeBridge");
            Piece piece = prefab ? prefab.GetComponent<Piece>() : null;
            if (piece == null) return;
            GameObject span = new GameObject("PotatoWright_RopeBridge_iconspan");
            try
            {
                Swag.BridgeLook(span, new Vector3(5f, 0f, 0f), Vector3.down, 0.12f, false);
                Sprite icon = PieceIcons.FromRenderers("PotatoWright_RopeBridge", span, Quaternion.Euler(22f, 35f, 0f));
                if (icon) piece.m_icon = icon;
                Plugin.Debug("Rope bridge icon " + (bool)icon);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(span);
            }
        }

        // Called by PortcullisPiece.Create, after the pillar. Saved in worlds: never rename.
        internal static void ValgrindLintel()
        {
            LintelStone = new PieceLook("valgrind_beam", PortcullisPiece.BlockTone, 0f, "ironchest", null, 0f).Material;
            Add(PortcullisPiece.SpanName, "piece_potatowright_valgrind_span", Lintel, false, "stone_wall_4x2", "piece_stonecutter", "Stone", 16, null,
                "piece_potatowright_valgrind_span_description", "Building");
            if (GUIManager.IsHeadless()) return;
            GameObject prefab = PrefabManager.Instance.GetPrefab(PortcullisPiece.SpanName);
            Piece piece = prefab ? prefab.GetComponent<Piece>() : null;
            if (piece == null) return;
            GameObject span = new GameObject(PortcullisPiece.SpanName + "_iconspan");
            try
            {
                Swag.LintelLook(span, 2f, false);
                Sprite icon = PieceIcons.FromRenderers(PortcullisPiece.SpanName, span, Quaternion.Euler(10f, 30f, 0f));
                if (icon) piece.m_icon = icon;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(span);
            }
        }

        private static Sprite ItemIcon(string item)
        {
            GameObject prefab = PrefabManager.Instance.GetPrefab(item);
            ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
            Sprite[] icons = drop ? drop.m_itemData.m_shared.m_icons : null;
            return (icons != null && icons.Length > 0) ? icons[0] : null;
        }

        private static void Add(string name, string token, int kind, bool links, string baseName, string station, string item, int amount, Sprite icon,
            string description = "piece_potatowright_swag_description", string category = "Furniture", RequirementConfig extra = null)
        {
            CustomPiece custom = new CustomPiece(name, baseName, new PieceConfig
            {
                Name = "$" + token,
                Description = "$" + description,
                PieceTable = "Hammer",
                Category = category,
                CraftingStation = station,
                Requirements = extra == null ? new[] { new RequirementConfig(item, amount, 0, true) } : new[] { new RequirementConfig(item, amount, 0, true), extra },
            });
            GameObject prefab = custom.PiecePrefab;
            if (!prefab)
            {
                UnityEngine.Debug.LogWarning(Plugin.Tag + " " + baseName + " not found; no " + name + ".");
                return;
            }
            // Only the piece, its network view and its wear stay: every model, collider and child of the copied piece goes.
            foreach (Transform child in prefab.transform.Cast<Transform>().ToList())
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            foreach (Component c in prefab.GetComponents<Component>())
            {
                if (!(c is Transform) && !(c is ZNetView) && !(c is Piece) && !(c is WearNTear))
                {
                    UnityEngine.Object.DestroyImmediate(c);
                }
            }
            Piece piece = prefab.GetComponent<Piece>();
            piece.m_canRotate = false;
            piece.m_clipEverything = true;
            piece.m_noClipping = false;
            piece.m_groundPiece = false;
            piece.m_groundOnly = false;
            if (icon) piece.m_icon = icon;
            WearNTear wear = prefab.GetComponent<WearNTear>();
            if (wear)
            {
                wear.m_noSupportWear = false;
                wear.m_supports = false;
                wear.m_new = null;
                wear.m_worn = null;
                wear.m_broken = null;
                wear.m_fragmentRoots = null;
                wear.m_autoCreateFragments = false;
                wear.m_materialType = (kind == 0 || kind == Bridge) ? WearNTear.MaterialType.Wood : WearNTear.MaterialType.Iron;
                if (kind == Lintel)
                {
                    wear.m_supports = true;
                    wear.m_noSupportWear = true;
                    wear.m_materialType = WearNTear.MaterialType.Iron;
                }
            }
            // The first end snaps to other pieces' snap points, as any piece does.
            GameObject snap = new GameObject("$hud_snappoint_end");
            snap.transform.SetParent(prefab.transform, false);
            snap.tag = "snappoint";
            snap.SetActive(false);
            if (kind != Lintel) prefab.AddComponent<Steady>();
            else prefab.AddComponent<ShipSteady>();
            Swag swag = prefab.AddComponent<Swag>();
            swag.m_kind = kind;
            swag.m_links = links;
            PieceManager.Instance.AddPiece(custom);
            Plugin.Debug("Swag piece " + name + " (" + baseName + " copy, " + item + " x" + amount + " at " + station + ")");
        }
    }

    // On every swag piece. Draws it from its ZDO (placed) or as the placing preview (no ZDO).
    public sealed class Swag : MonoBehaviour, IPlaced
    {
        public int m_kind;
        public bool m_links;

        internal static readonly int EndKey = "PotatoWright_swagEnd".GetStableHashCode();
        internal static readonly int SagKey = "PotatoWright_swagSag".GetStableHashCode();

        // The game's support layers (WearNTear's support test): what an end can hang from.
        private static int s_holdMask;
        private static readonly Collider[] s_hits = new Collider[8];

        // Set by the placing code just before the game places the piece; read once by OnPlaced.
        internal static bool s_pending;
        internal static Vector3 s_pendingEnd;
        internal static float s_pendingSag;

        private ZNetView m_nview;
        private WearNTear m_wear;
        private GameObject m_visual;
        private Vector3 m_end;
        private float m_sag = -1f;

        // The placed swag's second end (its own space) and sag; Sag is below 0 until it has been drawn.
        internal Vector3 End => m_end;
        internal float Sag => m_sag;
        internal bool Placed => m_nview != null && m_nview.IsValid() && m_sag >= 0f;
        private int m_misses;
        private float m_start;
        private Transform m_lastParent;
        private bool m_parentKnown;

        // Build On Ship (Skarif) marks pieces built on a ship with this ZDO string and parents them to the ship once it
        // has loaded (ShipPiecesContainer.RegisterPiece).
        private static readonly int ShipParentKey = "ShipBuild_ParentUUID".GetStableHashCode();

        private static MaterialPropertyBlock s_red;
        private bool m_invalid;

        private const float LinkLength = 0.12f, LinkWidth = 0.07f, LinkWire = 0.013f;
        internal const float ChainWidth = 0.12f;
        // PotatoFarmer's hitching post rope: radius, sides, one turn of the three-strand lay every Twist metres, a ring of
        // the tube every Spacing metres (so the twist shows). The far tube is plain (no strands) and coarser.
        private const float RopeRadius = 0.028f, Twist = 0.14f, Spacing = 0.02f;
        private const int RopeSides = 12, FarSides = 6;
        private const float FarSpacing = 0.25f;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_wear = GetComponent<WearNTear>();
            m_start = Time.time;
            if (s_holdMask == 0)
            {
                // The game's support mask, plus vehicle (28) so an end on a ship's own hull or mast holds.
                s_holdMask = LayerMask.GetMask("piece", "Default", "static_solid", "Default_small", "terrain", "vehicle");
            }
            ZDO zdo = (m_nview != null) ? m_nview.GetZDO() : null;
            if (zdo == null)
            {
                // The placing preview: a short hanging stub until the first end is set.
                Preview(new Vector3(0f, -0.3f, 0f), 0f);
                return;
            }
            Vector3 end = zdo.GetVec3(EndKey, Vector3.zero);
            if (end != Vector3.zero)
            {
                Build(end, zdo.GetFloat(SagKey, 0.15f), true);
            }
            if (m_kind != SwagPieces.Lintel) InvokeRepeating(nameof(CheckEnds), UnityEngine.Random.Range(3f, 6f), 3f);
        }

        public void OnPlaced()
        {
            if (!s_pending || m_nview == null || !m_nview.IsValid())
            {
                return;
            }
            s_pending = false;
            ZDO zdo = m_nview.GetZDO();
            zdo.Set(EndKey, s_pendingEnd);
            zdo.Set(SagKey, s_pendingSag);
            Build(s_pendingEnd, s_pendingSag, true);
            Plugin.Debug("Swag " + name + " placed at " + transform.position + ", length " + s_pendingEnd.magnitude.ToString("0.00") + " m, sag " + s_pendingSag.ToString("0.00"));
        }

        // The preview while placing: rebuilt only when the end or the sag moved.
        internal void Preview(Vector3 end, float sag)
        {
            if (m_visual != null && (end - m_end).sqrMagnitude < 0.0001f && Mathf.Abs(sag - m_sag) < 0.001f)
            {
                return;
            }
            Build(end, sag, false);
        }

        private void Build(Vector3 end, float sag, bool placed)
        {
            m_end = end;
            m_sag = sag;
            if (m_visual != null)
            {
                Destroy(m_visual);
            }
            m_visual = new GameObject("swag");
            m_visual.transform.SetParent(transform, false);
            if (placed)
            {
                m_visual.layer = gameObject.layer;
            }
            if (m_kind == SwagPieces.Lintel)
            {
                BuildLintel(end.z, placed);
                return;
            }
            // The swag hangs along its own down: the piece is always placed upright (world up on land; the ship's up on a
            // ship, so it hangs straight for the deck however the ship rolls when it loads).
            Vector3 down = Vector3.down;
            List<Vector3> points = Points(Vector3.zero, end, down, sag, Mathf.Clamp(Mathf.CeilToInt(end.magnitude * 2f), 8, 130));
            // The placing preview rebuilds whenever the aim moves (every frame while aiming): beyond PreviewFull it draws
            // the far versions only (test-l: the full look took 6.0-6.2 ms a build for a 33 m black metal chain and 3.6 ms
            // for a 30 m rope, growing with length). Placed swags always get the full look.
            bool simple = !placed && end.magnitude > PreviewFull;
            if (m_kind == SwagPieces.Bridge)
            {
                if (!GUIManager.IsHeadless())
                {
                    BridgeLook(m_visual, end, down, sag, simple);
                }
            }
            else if (!GUIManager.IsHeadless() && simple)
            {
                if (m_kind == 0)
                {
                    TubeObject(m_visual, "rope_far", Tube(Resample(points, FarSpacing), FarSides, false));
                }
                else
                {
                    Line(m_visual, points, SwagPieces.FlatChain[m_kind], ChainWidth);
                }
            }
            else if (!GUIManager.IsHeadless())
            {
                if (m_kind == 0)
                {
                    RopeWithPlainFar(m_visual, Points(Vector3.zero, end, down, sag, Mathf.Clamp(Mathf.CeilToInt(end.magnitude * 8f), 16, 520)));
                }
                else if (!m_links)
                {
                    Line(m_visual, points, SwagPieces.FlatChain[m_kind], ChainWidth);
                }
                else
                {
                    LinksWithFlatFar(m_visual, Points(Vector3.zero, end, down, sag, Mathf.Clamp(Mathf.CeilToInt(end.magnitude * 8f), 16, 520)), points);
                }
            }
            m_invalid = false;
            if (placed)
            {
                if (m_kind == SwagPieces.Bridge) BridgeColliders(m_visual, Points(Vector3.zero, end, down, sag, Mathf.Clamp(Mathf.CeilToInt(end.magnitude * 2f), 8, 130)));
                else Colliders(m_visual, points);
                // A snap point at the second end too, so other swags can start from either end.
                GameObject snap = new GameObject("$hud_snappoint_end2");
                snap.transform.SetParent(transform, false);
                snap.transform.localPosition = end;
                snap.tag = "snappoint";
                snap.SetActive(false);
            }
        }

        private void BuildLintel(float length, bool placed)
        {
            LintelLook(m_visual, length, placed);
            m_invalid = false;
            if (!placed) return;
            float h = PortcullisPiece.BlockH;
            foreach (float z in new[] { 0f, length })
            {
                GameObject snap = new GameObject("$hud_snappoint_top");
                snap.transform.SetParent(transform, false);
                snap.transform.localPosition = new Vector3(0f, h, z);
                snap.tag = "snappoint";
                snap.SetActive(false);
            }
            GameObject end2 = new GameObject("$hud_snappoint_end2");
            end2.transform.SetParent(transform, false);
            end2.transform.localPosition = new Vector3(0f, 0f, length);
            end2.tag = "snappoint";
            end2.SetActive(false);
            if (m_wear != null)
            {
                // The game's support check finds the beam's colliders once; they exist only now.
                m_wear.m_comOffset = new Vector3(0f, h / 2f, length / 2f);
                m_wear.m_colliders = null;
                m_wear.m_bounds = null;
            }
        }

        // One stone beam from z = -half a pillar to length + half a pillar, wrapped in the pillar's own stone: the strip
        // (valgrind_beam, its lower 0.639 = four courses, 3.384 m long, seamless end to end) runs once round the beam's four
        // sides, scaled a little so a whole number of strips fits and the round closes without a seam; the top and the
        // underside carry the pillar's top (the texture's upper part).
        internal static void LintelLook(GameObject parent, float length, bool placed)
        {
            const float Front = 0.639344f, Strip = 3.384f;
            float w = PortcullisPiece.BlockD / 2f, h = PortcullisPiece.BlockH;
            float z0 = -PortcullisPiece.PillarW / 2f, z1 = length + PortcullisPiece.PillarW / 2f, lb = z1 - z0, per = 2f * lb + 4f * w;
            float k = Mathf.Max(1, Mathf.RoundToInt(per / Strip)) / per;
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> tri = new List<int>();
            // Every face is a grid every 4 cm. Each point of the box is then moved onto a box with rounded edges (radius
            // EdgeR, a little uneven like the pillar's worn corners: the user, 2026-12-06: "The edges are too sharp, needs
            // to match the pillar") and pushed in along that surface by the strip's relief (valgrind_beam_h: the stones'
            // faces stand out, their joints sink up to 6 cm), easing out towards the edges so the faces close.
            const float EdgeR = 0.09f, Cell = 0.04f;
            float[,] relief = LintelRelief();
            Vector3 lo = new Vector3(-w + EdgeR, EdgeR, z0 + EdgeR), hi = new Vector3(w - EdgeR, h - EdgeR, z1 - EdgeR);
            Vector3 Round(Vector3 p, out Vector3 n)
            {
                Vector3 q = Vector3.Max(lo, Vector3.Min(hi, p));
                Vector3 d = p - q;
                n = d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.up;
                // Worn, uneven edges: the radius wanders with the place along the edge.
                float wear = (Mathf.PerlinNoise(p.x * 3.1f + p.z * 2.3f + 11f, p.y * 2.7f + p.z * 1.3f) - 0.5f) * 0.05f;
                float out_ = Mathf.Min(EdgeR, d.magnitude);
                float edgeAmount = 1f - Mathf.Clamp01((d.magnitude > 1e-5f ? Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.z))) / d.magnitude : 1f) * 1.02f - 0.02f);
                return q + n * (out_ - Mathf.Max(0f, wear) * Mathf.Clamp01(edgeAmount * 4f));
            }
            // A face seen from outside: corner a, across (right) and up vectors; uvAt gives the strip position, reliefOn
            // whether the side relief applies (the long sides and ends, not the top and underside).
            // The relief at a point of the box, the same from every face that point is on, so the faces close: the sides'
            // strip at the nearest place round the outline, carried 15 cm onto the top and underside, so the stones and
            // their joints run over the rounded edges like the pillar's.
            float Depth(Vector3 p)
            {
                float dxp = w - p.x, dzp = z1 - p.z, dxn = p.x + w, dzn = p.z - z0;
                float e = Mathf.Min(Mathf.Min(dxp, dxn), Mathf.Min(dzp, dzn)), s;
                if (e == dxp) s = p.z - z0;
                else if (e == dzp) s = lb + (w - p.x);
                else if (e == dxn) s = lb + 2f * w + (z1 - p.z);
                else s = 2f * lb + 2f * w + (p.x + w);
                float f = Mathf.Clamp01(1f - Mathf.Max(0f, e) / 0.15f);
                return Relief(relief, s * k, Mathf.Clamp01(p.y / h)) * f * f * (3f - 2f * f);
            }
            void Face(Vector3 a, Vector3 right, Vector3 up, System.Func<float, float, Vector2> uvAt, bool reliefOn)
            {
                float lu = right.magnitude, lv = up.magnitude;
                int nu = Mathf.Max(2, Mathf.CeilToInt(lu / Cell)), nv = Mathf.Max(2, Mathf.CeilToInt(lv / Cell));
                int i0 = v.Count;
                for (int j = 0; j <= nv; j++)
                {
                    for (int i = 0; i <= nu; i++)
                    {
                        float x = lu * i / nu, y = lv * j / nv;
                        Vector2 t = uvAt(x, y);
                        Vector3 box = a + right * ((float)i / nu) + up * ((float)j / nv);
                        Vector3 p = Round(box, out Vector3 n);
                        if (relief != null) p -= n * Depth(box);
                        v.Add(p);
                        uv.Add(t);
                    }
                }
                for (int j = 0; j < nv; j++)
                {
                    for (int i = 0; i < nu; i++)
                    {
                        int q = i0 + j * (nu + 1) + i;
                        tri.AddRange(new[] { q, q + nu + 1, q + nu + 2, q, q + nu + 2, q + 1 });
                    }
                }
            }
            // The four sides, once round the beam (u continues across the corners), then the top and the underside.
            void Side(Vector3 a, Vector3 b, float s0) => Face(a, b - a, Vector3.up * h, (x, y) => new Vector2((s0 + x) * k, Front * y / h), true);
            Side(new Vector3(w, 0f, z0), new Vector3(w, 0f, z1), 0f);
            Side(new Vector3(w, 0f, z1), new Vector3(-w, 0f, z1), lb);
            Side(new Vector3(-w, 0f, z1), new Vector3(-w, 0f, z0), lb + 2f * w);
            Side(new Vector3(-w, 0f, z0), new Vector3(w, 0f, z0), 2f * lb + 2f * w);
            // Top (seen from above, right = +x, up = +z) and underside (right = -x), so both face outward.
            Face(new Vector3(-w, h, z0), new Vector3(2f * w, 0f, 0f), new Vector3(0f, 0f, lb), (x, y) => new Vector2((z0 + y) / Strip, Front + (1f - Front) * x / (2f * w)), false);
            Face(new Vector3(w, 0f, z0), new Vector3(-2f * w, 0f, 0f), new Vector3(0f, 0f, lb), (x, y) => new Vector2((z0 + y) / Strip, 1f - (1f - Front) * x / (2f * w)), false);
            Mesh mesh = new Mesh { name = "valgrind_lintel_" + length.ToString("0.00"), indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            GameObject go = new GameObject("stone");
            go.layer = parent.layer;
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            if (SwagPieces.LintelStone) r.sharedMaterial = SwagPieces.LintelStone;
            if (placed)
            {
                GameObject c = new GameObject("collider");
                c.layer = parent.layer;
                c.transform.SetParent(parent.transform, false);
                BoxCollider box = c.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, h / 2f, (z0 + z1) / 2f);
                box.size = new Vector3(2f * w, h, lb);
            }
        }

        // The Valgrind pillar, built like the lintel from the same stone strip and relief so the two are one stone (the user,
        // 2026-12-08: "They are different stone" ... "Either match vanilla or match each other"): a 1 x 4 x 1 m box with
        // rounded worn edges, the strip wrapped once round it in two 2 m courses (the upper one turned half way round so
        // the joints don't line up), and a short chiselled slot for the lever on the front and the back.
        internal static void PillarLook(GameObject parent)
        {
            const float Front = 0.639344f, EdgeR = 0.09f, Cell = 0.04f;
            const float SlitHalfW = 0.1f, SlitHalfH = 0.36f, SlitDepth = 0.1f, SlitMax = 0.125f, SlitSlope = 0.45f;
            // The slot's own small texture: per side a tile this wide (measured along the cut surface) and tall, at the
            // face's 64 texels a metre; SlotShade is how much darker the stone is at the slot's floor than at its lip (the user,
            // 2026-12-08, on 0.55: "Slot looks good, shape wise. Needs to be darker."; on 0.74: "Needs to be slightly darker."; on 0.81: "go to 18%"), reached SlotShadeBy metres down.
            const float TileA = 0.25f, TileH = 0.5f, SlotShade = 0.82f, SlotShadeBy = 0.07f;
            const int TileW = 32, TileRows = 66;
            float w = PortcullisPiece.PillarW / 2f, d = PortcullisPiece.PillarD / 2f, h = PortcullisPiece.PillarH, band = PortcullisPiece.BlockH;
            float per = 4f * w + 4f * d, k = 1f / per;
            if (!SwagPieces.LintelStone) SwagPieces.LintelStone = new PieceLook("valgrind_beam", PortcullisPiece.BlockTone, 0f, "ironchest", null, 0f).Material;
            float[,] relief = LintelRelief();
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> tri = new List<int>();
            List<float> slitAt = new List<float>();
            List<int> slotTri = new List<int>();
            Material slotStone = null;
            int slotTile = -1;
            Vector3 lo = new Vector3(-w + EdgeR, EdgeR, -d + EdgeR), hi = new Vector3(w - EdgeR, h - EdgeR, d - EdgeR);
            Vector3 Round(Vector3 p, out Vector3 n)
            {
                Vector3 q = Vector3.Max(lo, Vector3.Min(hi, p));
                Vector3 dd = p - q;
                n = dd.sqrMagnitude > 1e-10f ? dd.normalized : Vector3.up;
                float wear = (Mathf.PerlinNoise(p.x * 3.1f + p.z * 2.3f + 11f, p.y * 2.7f + p.z * 1.3f) - 0.5f) * 0.05f;
                float out_ = Mathf.Min(EdgeR, dd.magnitude);
                float edgeAmount = 1f - Mathf.Clamp01((dd.magnitude > 1e-5f ? Mathf.Max(Mathf.Abs(dd.x), Mathf.Max(Mathf.Abs(dd.y), Mathf.Abs(dd.z))) / dd.magnitude : 1f) * 1.02f - 0.02f);
                return q + n * (out_ - Mathf.Max(0f, wear) * Mathf.Clamp01(edgeAmount * 4f));
            }
            // Place round the outline (from the front face's right corner, going right to left seen from the front) of
            // the side nearest p; the same order as the faces below.
            float Around(Vector3 p, out float e, out bool frontBack)
            {
                float dzp = d - p.z, dxp = w - p.x, dzn = p.z + d, dxn = p.x + w;
                e = Mathf.Min(Mathf.Min(dxp, dxn), Mathf.Min(dzp, dzn));
                frontBack = e == dzp || e == dzn;
                if (e == dzp) return w - p.x;
                if (e == dxn) return 2f * w + (d - p.z);
                if (e == dzn) return 2f * w + 2f * d + (p.x + w);
                return 4f * w + 2f * d + (p.z + d);
            }
            // Where the lever comes out of the stone, front and back: a slot chiselled into the face, about 70 cm tall, 20 cm
            // wide and 10 to 12 cm deep, with steep sides, rounded ends and an outline that wanders and differs front and
            // back. It is the same stone with its own relief and no dark material; its inside has its own vertices, mapped by
            // the distance along the cut surface, so the stone isn't stretched on its walls. The user, 2026-12-08: a 30 cm
            // slot was too deep ("The texture is stretched inside the slot. it doesn't need to be so deep"), a flat dark
            // groove was "just black paint", and a 6.5 cm groove did not show in game at all ("Avoid the extremes and
            // uncanny"). The lever's ring reaches 12 cm in front of its pivot, which sits 26 cm in, so it stays in the stone.
            // A slot this shallow is fully lit when the sun is in front of it, so its stone is also drawn darker the deeper it
            // lies (Bake below): a soft falloff from the lip to the floor in the stone's own texture, never a flat fill.
            // Sines, not Mathf.PerlinNoise, so Tools/wright/render_valgrind_built.py draws exactly this shape.
            float Wobble(float a, float seed) => 0.5f * Mathf.Sin(a * 7.3f + seed) + 0.3f * Mathf.Sin(a * 17.1f + seed * 2.3f) + 0.2f * Mathf.Sin(a * 31.7f + seed * 5.1f);
            float Slit(Vector3 p, bool frontBack, float e)
            {
                if (!frontBack) return 0f;
                float seed = p.z > 0f ? 1.7f : 4.9f, y = p.y - PortcullisPiece.LeverY;
                float x = p.x - 0.012f * Wobble(p.y, seed + 3f);
                float halfW = SlitHalfW + 0.018f * Wobble(p.y * 1.3f, seed), halfH = SlitHalfH + 0.04f * Wobble(p.x * 6f, seed + 1f);
                float ax = x / halfW, ay = y / halfH;
                float r = Mathf.Sqrt(ax * ax + ay * ay * ay * ay);
                float t = Mathf.Clamp01((1f - r) / SlitSlope), face = Mathf.Clamp01(1f - e / 0.01f);
                return SlitDepth * t * t * (3f - 2f * t) * (1f + 0.12f * Wobble(p.x * 9f + p.y * 4f, seed + 2f)) * face;
            }
            // Relief of course b at height y (t 0 at the course's foot, 1 at its top); u turned half round on odd courses.
            float CourseRelief(float s, float y, int b, float f)
            {
                if (relief == null) return 0f;
                float t = Mathf.Clamp01((y - b * band) / band);
                return Relief(relief, s * k + (b % 2 == 1 ? 0.5f : 0f), t) * f * f * (3f - 2f * f);
            }
            int courses = Mathf.CeilToInt(h / band - 0.001f);
            float Depth(Vector3 p, int b)
            {
                float s = Around(p, out float e, out bool fb);
                float f = Mathf.Clamp01(1f - Mathf.Max(0f, e) / 0.15f);
                float r = CourseRelief(s, p.y, b, f);
                // On a seam between courses both grids take the shallower of the two, so they meet without a crack.
                float seam = p.y / band;
                if (Mathf.Abs(seam - Mathf.Round(seam)) < 1e-4f && Mathf.Round(seam) > 0f && Mathf.Round(seam) < courses)
                {
                    int lower = Mathf.RoundToInt(seam) - 1;
                    r = Mathf.Min(CourseRelief(s, p.y, lower, f), CourseRelief(s, p.y, lower + 1, f));
                }
                // The slot is cut into the stones' own relief, but never deeper than SlitMax: the lever's ring (from 14 cm in)
                // must stay inside the stone.
                return Mathf.Max(r, Mathf.Min(r + Slit(p, fb, e), SlitMax));
            }
            // A grid seen from outside (up x right points out, as in LintelLook); uvAt gets the grid point and its offset along right.
            void Face(Vector3 a, Vector3 right, Vector3 up, float cellU, int b, System.Func<Vector3, float, Vector2> uvAt)
            {
                float lu = right.magnitude, lv = up.magnitude;
                int nu = Mathf.Max(2, Mathf.CeilToInt(lu / cellU - 0.001f)), nv = Mathf.Max(2, Mathf.CeilToInt(lv / Cell - 0.001f));
                int i0 = v.Count;
                for (int j = 0; j <= nv; j++)
                {
                    for (int i = 0; i <= nu; i++)
                    {
                        Vector3 box = a + right * ((float)i / nu) + up * ((float)j / nv);
                        Vector3 p = Round(box, out Vector3 n);
                        p -= n * Depth(box, b);
                        v.Add(p);
                        uv.Add(uvAt(box, lu * i / nu));
                        Around(box, out float eAt, out bool fbAt);
                        slitAt.Add(Slit(box, fbAt, eAt));
                    }
                }
                // A grid point's twin inside the slot: the same place, but its texture position counted along the cut
                // surface from the face's middle column, so the slot's walls get as much stone as they are deep.
                Dictionary<int, int> twins = new Dictionary<int, int>();
                int Twin(int q)
                {
                    if (twins.TryGetValue(q, out int t)) return t;
                    int i = (q - i0) % (nu + 1), row = q - i, mid = nu / 2, j = (row - i0) / (nu + 1);
                    float arc = 0f, step = lu / nu;
                    for (int m = Mathf.Min(i, mid); m < Mathf.Max(i, mid); m++)
                    {
                        float fall = slitAt[row + m + 1] - slitAt[row + m];
                        arc += Mathf.Sqrt(step * step + fall * fall);
                    }
                    if (i < mid) arc = -arc;
                    t = v.Count;
                    v.Add(v[q]);
                    if (slotStone != null && slotTile >= 0)
                    {
                        float y = a.y + lv * j / nv;
                        uv.Add(new Vector2((slotTile + (arc + TileA) / (2f * TileA)) / 2f, (y - (PortcullisPiece.LeverY - TileH)) / (2f * TileH)));
                    }
                    else uv.Add(new Vector2(uv[q].x + (arc - (i - mid) * step) * k, uv[q].y));
                    slitAt.Add(slitAt[q]);
                    twins[q] = t;
                    return t;
                }
                for (int j = 0; j < nv; j++)
                {
                    for (int i = 0; i < nu; i++)
                    {
                        int q = i0 + j * (nu + 1) + i, q1 = q + 1, q2 = q + nu + 1, q3 = q + nu + 2;
                        bool slot = Mathf.Max(Mathf.Max(slitAt[q], slitAt[q1]), Mathf.Max(slitAt[q2], slitAt[q3])) > 1e-4f;
                        if (slot)
                        {
                            q = Twin(q);
                            q1 = Twin(q1);
                            q2 = Twin(q2);
                            q3 = Twin(q3);
                        }
                        (slot && slotStone != null ? slotTri : tri).AddRange(new[] { q, q2, q3, q, q3, q1 });
                    }
                }
            }
            Vector2 CapUV(Vector3 box, float x) => new Vector2((box.z + d) / 3.384f, Front + (1f - Front) * (box.x + w) / (2f * w));
            // The four sides, course by course, each with its own place round the outline (no wrap inside a face).
            void Side(Vector3 a, Vector3 right, float s0, float cellU)
            {
                for (int b = 0; b < courses; b++)
                {
                    float y0 = b * band, y1 = Mathf.Min(h, y0 + band);
                    int course = b;
                    Face(a + Vector3.up * y0, right, Vector3.up * (y1 - y0), cellU, b,
                        (box, x) => new Vector2((s0 + x) * k + (course % 2 == 1 ? 0.5f : 0f), Front * Mathf.Clamp01((box.y - course * band) / band)));
                }
            }
            // The slots' texture: for each side and each texel, the face's own stone at that place along the cut surface,
            // darkened by how deep the slot is there. Null on a server without graphics or when the stone can't be read;
            // the slot then keeps the face's material.
            Texture2D Bake()
            {
                if (GUIManager.IsHeadless()) return null;
                string path = System.IO.Path.Combine(Assets.Dir, "valgrind_beam_d.png");
                if (!System.IO.File.Exists(path)) return null;
                Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                bool read = ImageConversion.LoadImage(source, System.IO.File.ReadAllBytes(path), false);
                Color32[] stone = read ? source.GetPixels32() : null;
                int sw = source.width, sh = source.height;
                UnityEngine.Object.Destroy(source);
                if (stone == null || stone.Length != sw * sh) return null;
                const int Steps = 160;
                const float Span = 0.2f;
                float[] arcAt = new float[Steps + 1], depthAt = new float[Steps + 1];
                Color32[] px = new Color32[2 * TileW * TileRows];
                for (int tile = 0; tile < 2; tile++)
                {
                    bool back = tile == 1;
                    float s0 = back ? 2f * w + 2f * d : 0f;
                    for (int row = 0; row < TileRows; row++)
                    {
                        float y = PortcullisPiece.LeverY - TileH + (row + 0.5f) / TileRows * 2f * TileH;
                        int course = Mathf.Clamp(Mathf.FloorToInt(y / band), 0, courses - 1);
                        int sy = Mathf.Clamp(Mathf.FloorToInt(Front * Mathf.Clamp01((y - course * band) / band) * sh), 0, sh - 1);
                        for (int n = 0; n <= Steps; n++)
                        {
                            // c runs along the face's "right": -x on the front, +x on the back.
                            float c = -Span + 2f * Span * n / Steps;
                            depthAt[n] = Slit(new Vector3(back ? c : -c, y, back ? -d : d), true, 0f);
                            float fall = n > 0 ? depthAt[n] - depthAt[n - 1] : 0f, step = 2f * Span / Steps;
                            arcAt[n] = n > 0 ? arcAt[n - 1] + Mathf.Sqrt(step * step + fall * fall) : 0f;
                        }
                        float middle = arcAt[Steps / 2];
                        int at = 0;
                        for (int col = 0; col < TileW; col++)
                        {
                            float along = -TileA + (col + 0.5f) / TileW * 2f * TileA;
                            while (at < Steps && arcAt[at] - middle < along) at++;
                            float u = (s0 + w + along) * k + (course % 2 == 1 ? 0.5f : 0f);
                            int sx = Mathf.Clamp(Mathf.FloorToInt((u - Mathf.Floor(u)) * sw), 0, sw - 1);
                            float deep = Mathf.Clamp01(depthAt[at] / SlotShadeBy), f = 1f - SlotShade * deep * deep * (3f - 2f * deep);
                            Color32 from = stone[sy * sw + sx];
                            px[row * 2 * TileW + tile * TileW + col] = new Color32((byte)(from.r * f), (byte)(from.g * f), (byte)(from.b * f), 255);
                        }
                    }
                }
                Texture2D baked = new Texture2D(2 * TileW, TileRows, TextureFormat.RGBA32, true) { name = "valgrind_slot", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                baked.SetPixels32(px);
                baked.Apply(true, true);
                return baked;
            }
            Texture2D slotTexture = SwagPieces.LintelStone ? Bake() : null;
            if (slotTexture)
            {
                slotStone = new Material(SwagPieces.LintelStone) { name = "potato_valgrind_slot" };
                slotStone.SetTexture("_MainTex", slotTexture);
                // The face's bump map is laid out for the face, not for the slot's tile.
                if (slotStone.HasProperty("_BumpMap")) slotStone.SetTexture("_BumpMap", null);
            }
            slotTile = 0;
            Side(new Vector3(w, 0f, d), new Vector3(-2f * w, 0f, 0f), 0f, 0.02f);
            slotTile = -1;
            Side(new Vector3(-w, 0f, d), new Vector3(0f, 0f, -2f * d), 2f * w, Cell);
            slotTile = 1;
            Side(new Vector3(-w, 0f, -d), new Vector3(2f * w, 0f, 0f), 2f * w + 2f * d, 0.02f);
            slotTile = -1;
            Side(new Vector3(w, 0f, -d), new Vector3(0f, 0f, 2f * d), 4f * w + 2f * d, Cell);
            // Top (up x right = +y) and underside (-y).
            Face(new Vector3(-w, h, -d), new Vector3(2f * w, 0f, 0f), new Vector3(0f, 0f, 2f * d), Cell, courses - 1, CapUV);
            Face(new Vector3(-w, 0f, d), new Vector3(2f * w, 0f, 0f), new Vector3(0f, 0f, -2f * d), Cell, 0, CapUV);
            Mesh mesh = new Mesh { name = "valgrind_pillar_built", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = slotTri.Count > 0 ? 2 : 1;
            mesh.SetTriangles(tri, 0);
            if (slotTri.Count > 0) mesh.SetTriangles(slotTri, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            GameObject go = new GameObject("model");
            go.layer = parent.layer;
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            if (slotTri.Count > 0) renderer.sharedMaterials = new[] { SwagPieces.LintelStone, slotStone };
            else renderer.sharedMaterial = SwagPieces.LintelStone;
        }



        private static float[,] s_relief;
        private static bool s_reliefRead;

        // valgrind_beam_h.bytes: width, height (int32), then a byte per texel, how deep the surface sinks (0.25 mm steps);
        // row 0 is the strip's top.
        private static float[,] LintelRelief()
        {
            if (s_reliefRead) return s_relief;
            s_reliefRead = true;
            string path = System.IO.Path.Combine(Assets.Dir, "valgrind_beam_h.bytes");
            if (!System.IO.File.Exists(path))
            {
                Plugin.Log.LogWarning("Missing " + path);
                return null;
            }
            byte[] b = System.IO.File.ReadAllBytes(path);
            int w = System.BitConverter.ToInt32(b, 0), hh = System.BitConverter.ToInt32(b, 4);
            if (w <= 0 || hh <= 0 || b.Length < 8 + w * hh) return null;
            s_relief = new float[hh, w];
            for (int r = 0; r < hh; r++)
            for (int c = 0; c < w; c++)
            {
                s_relief[r, c] = b[8 + r * w + c] / 4000f;
            }
            return s_relief;
        }

        // Depth at strip position u (wraps every strip) and height t (0 bottom .. 1 top), bilinear.
        private static float Relief(float[,] map, float u, float t)
        {
            int rows = map.GetLength(0), cols = map.GetLength(1);
            float fx = (u - Mathf.Floor(u)) * cols - 0.5f, fy = (1f - t) * (rows - 1);
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, rows - 2);
            float ax = fx - x0, ay = Mathf.Clamp01(fy - y0);
            int xa = ((x0 % cols) + cols) % cols, xb = (xa + 1) % cols;
            float top = Mathf.Lerp(map[y0, xa], map[y0, xb], ax), bottom = Mathf.Lerp(map[y0 + 1, xa], map[y0 + 1, xb], ax);
            return Mathf.Lerp(top, bottom, ay);
        }

        // The preview turns red when it can't be placed. The game's highlight (MaterialMan) only colours mesh renderers it
        // found when it first coloured the preview; the swag's are line renderers and get rebuilt, so it does its own.
        internal void SetInvalid(bool invalid)
        {
            if (invalid == m_invalid || m_visual == null)
            {
                return;
            }
            m_invalid = invalid;
            if (s_red == null)
            {
                s_red = new MaterialPropertyBlock();
                s_red.SetColor("_Color", Color.red);
                s_red.SetColor("_EmissionColor", Color.red * 0.7f);
            }
            foreach (Renderer r in m_visual.GetComponentsInChildren<Renderer>(true))
            {
                r.SetPropertyBlock(invalid ? s_red : null);
            }
        }

        // The game's own sag (LineConnect): the middle hangs (distance / 2) x sag below the straight line.
        internal static List<Vector3> Points(Vector3 a, Vector3 b, Vector3 down, float sag, int count)
        {
            List<Vector3> list = new List<Vector3>(count);
            float half = Vector3.Distance(a, b) / 2f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                float k = Mathf.Abs(0.5f - t) * 2f;
                k = 1f - k * k;
                list.Add(Vector3.Lerp(a, b, t) + down * half * sag * k);
            }
            return list;
        }

        internal static LineRenderer Line(GameObject parent, List<Vector3> points, Material material, float width)
        {
            GameObject go = new GameObject("line");
            go.transform.SetParent(parent.transform, false);
            go.layer = parent.layer;
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Tile;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.widthMultiplier = width;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            line.receiveShadows = true;
            if (material) line.sharedMaterial = material;
            line.positionCount = points.Count;
            line.SetPositions(points.ToArray());
            return line;
        }

        // A long swag is drawn in sections of about this length, each with its own LODGroup: the game's LOD switch goes by
        // how tall an object's bounds look on screen, so one 48 m rope would keep its close-up mesh from far away.
        internal const float SectionLength = 8f;

        // The longest placing preview drawn with the full look (1.0.0's longest swag).
        private const float PreviewFull = 16f;

        // The rope: the twisted tube up close, a plain six-sided tube beyond (LODGroup, same switch distances as the links),
        // in sections (SectionLength) that join without a seam (one curve, the twist carried on).
        private static void RopeWithPlainFar(GameObject parent, List<Vector3> curve)
        {
            List<Vector3> fine = Resample(curve, Spacing), coarse = Resample(curve, FarSpacing);
            int sections = Mathf.Max(1, Mathf.CeilToInt(Length(curve) / SectionLength));
            for (int c = 0; c < sections; c++)
            {
                GameObject section = Section(parent, c);
                Renderer near = TubeObject(section, "rope", TubeRange(fine, Cut(fine, c, sections), Cut(fine, c + 1, sections), RopeSides, true, RopeRadius));
                Renderer far = TubeObject(section, "rope_far", TubeRange(coarse, Cut(coarse, c, sections), Cut(coarse, c + 1, sections), FarSides, false, RopeRadius));
                LODGroup lod = section.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(0.04f, new Renderer[] { near }),
                    new LOD(0.004f, new Renderer[] { far }),
                });
                lod.RecalculateBounds();
            }
        }

        private static GameObject Section(GameObject parent, int index)
        {
            GameObject go = new GameObject("section_" + index);
            go.transform.SetParent(parent.transform, false);
            go.layer = parent.layer;
            return go;
        }

        // Where section c of n starts in a list of evenly spaced points (the last point of one section is the first of the
        // next).
        private static int Cut(List<Vector3> points, int c, int n)
        {
            return Mathf.RoundToInt((float)c * (points.Count - 1) / n);
        }

        private static float Length(List<Vector3> points)
        {
            float total = 0f;
            for (int i = 1; i < points.Count; i++) total += Vector3.Distance(points[i - 1], points[i]);
            return total;
        }

        private static Renderer TubeObject(GameObject parent, string name, Mesh mesh)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.layer = parent.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            if (SwagPieces.Rope) r.sharedMaterial = SwagPieces.Rope;
            return r;
        }

        // Points every `spacing` metres along the curve (PotatoFarmer's Post.Resample; 3300 at most, so a 64 m rope keeps
        // its 2 cm rings).
        internal static List<Vector3> Resample(List<Vector3> points, float spacing)
        {
            float total = 0f;
            for (int i = 1; i < points.Count; i++) total += Vector3.Distance(points[i - 1], points[i]);
            int count = Mathf.Clamp(Mathf.CeilToInt(total / spacing), 2, 3300) + 1;
            List<Vector3> result = new List<Vector3>(count);
            int seg = 1;
            float segStart = 0f, segLength = Vector3.Distance(points[0], points[1]);
            for (int i = 0; i < count; i++)
            {
                float d = total * i / (count - 1);
                while (seg < points.Count - 1 && d > segStart + segLength)
                {
                    segStart += segLength;
                    seg++;
                    segLength = Vector3.Distance(points[seg - 1], points[seg]);
                }
                result.Add(Vector3.Lerp(points[seg - 1], points[seg], segLength > 0f ? Mathf.Clamp01((d - segStart) / segLength) : 0f));
            }
            return result;
        }

        // A round tube through the points, in the swag's local space (PotatoFarmer's Post.Tube). With strands, the surface
        // swells over each of the three strands and dips into the grooves between them, twisting along the rope.
        internal static Mesh Tube(List<Vector3> points, int sides, bool strands, float radius = RopeRadius)
        {
            return TubeRange(points, 0, points.Count - 1, sides, strands, radius);
        }

        // The tube through points[from..to] of a longer curve: each ring faces along the whole curve and the twist runs on
        // from the start of the curve, so sections side by side join without a seam.
        internal static Mesh TubeRange(List<Vector3> all, int from, int to, int sides, bool strands, float radius)
        {
            int rings = to - from + 1;
            Vector3[] vertices = new Vector3[rings * (sides + 1)];
            Vector3[] normals = new Vector3[vertices.Length];
            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[(rings - 1) * sides * 6];
            float along = 0f;
            for (int i = 1; i <= from; i++) along += Vector3.Distance(all[i], all[i - 1]);
            for (int r = 0; r < rings; r++)
            {
                int i = from + r;
                Vector3 dir = (i < all.Count - 1 ? all[i + 1] - all[i] : all[i] - all[i - 1]).normalized;
                if (r > 0) along += Vector3.Distance(all[i], all[i - 1]);
                Vector3 a = Vector3.Cross(dir, Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up).normalized;
                Vector3 b = Vector3.Cross(dir, a);
                for (int k = 0; k <= sides; k++)
                {
                    float angle = k * Mathf.PI * 2f / sides;
                    Vector3 n = a * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                    int v = r * (sides + 1) + k;
                    float swell = 1f;
                    if (strands)
                    {
                        float lay = 3f * k / sides - along / Twist;
                        swell = 0.84f + 0.16f * Mathf.Cos(lay * Mathf.PI * 2f);
                    }
                    else
                    {
                        swell = 0.92f;
                    }
                    vertices[v] = all[i] + n * (radius * swell);
                    normals[v] = n;
                    uvs[v] = new Vector2(k / (float)sides, along / Twist);
                }
            }
            int tri = 0;
            for (int i = 0; i < rings - 1; i++)
            {
                for (int k = 0; k < sides; k++)
                {
                    int v0 = i * (sides + 1) + k, v1 = v0 + 1, v2 = v0 + sides + 1, v3 = v2 + 1;
                    triangles[tri++] = v0; triangles[tri++] = v2; triangles[tri++] = v1;
                    triangles[tri++] = v1; triangles[tri++] = v2; triangles[tri++] = v3;
                }
            }
            Mesh mesh = new Mesh { name = "potatowright_rope" };
            if (vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        // 3D links along the curve, and the flat chain beyond close range (LODGroup), in sections (SectionLength); the links
        // keep their spacing and quarter turns across the sections.
        private void LinksWithFlatFar(GameObject parent, List<Vector3> fine, List<Vector3> coarse)
        {
            int links = LinkCount(fine);
            int sections = Mathf.Max(1, Mathf.CeilToInt(Length(fine) / SectionLength));
            for (int c = 0; c < sections; c++)
            {
                GameObject section = Section(parent, c);
                GameObject go = new GameObject("links");
                go.transform.SetParent(section.transform, false);
                go.layer = section.layer;
                int first = Mathf.RoundToInt((float)c * (links + 1) / sections), last = Mathf.RoundToInt((float)(c + 1) * (links + 1) / sections) - 1;
                go.AddComponent<MeshFilter>().sharedMesh = LinkMesh(fine, m_kind == 3, first, last);
                MeshRenderer r = go.AddComponent<MeshRenderer>();
                if (SwagPieces.LinkMetal[m_kind]) r.sharedMaterial = SwagPieces.LinkMetal[m_kind];
                LineRenderer far = Line(section, coarse.GetRange(Cut(coarse, c, sections), Cut(coarse, c + 1, sections) - Cut(coarse, c, sections) + 1), SwagPieces.FlatChain[m_kind], ChainWidth);
                LODGroup lod = section.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(0.04f, new Renderer[] { r }),
                    new LOD(0.004f, new Renderer[] { far }),
                });
                lod.RecalculateBounds();
            }
        }

        // How many link pitches fit along the path (links 0 to this number are drawn).
        private static int LinkCount(List<Vector3> path)
        {
            return Mathf.Max(1, Mathf.FloorToInt(Length(path) / (LinkLength - 2f * LinkWire)));
        }

        internal static Mesh LinkMesh(List<Vector3> path, bool spikes)
        {
            return LinkMesh(path, spikes, 0, LinkCount(path));
        }

        // Interlocking links, each turned a quarter from the one before, a link every inner length along the curve (links
        // first to last of the whole path).
        internal static Mesh LinkMesh(List<Vector3> path, bool spikes, int first, int last)
        {
            float pitch = LinkLength - 2f * LinkWire;
            List<Vector3> v = new List<Vector3>();
            List<Vector3> n = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> tri = new List<int>();
            float total = 0f;
            List<float> along = new List<float> { 0f };
            for (int i = 1; i < path.Count; i++)
            {
                total += Vector3.Distance(path[i - 1], path[i]);
                along.Add(total);
            }
            const int ring = 10, sides = 4;
            float straight = LinkLength - LinkWidth, bend = LinkWidth / 2f - LinkWire;
            int seg = 0;
            for (int l = first; l <= last; l++)
            {
                float d = Mathf.Min(l * pitch, total);
                while (seg < along.Count - 2 && along[seg + 1] < d) seg++;
                float f = (along[seg + 1] - along[seg]) > 1e-5f ? (d - along[seg]) / (along[seg + 1] - along[seg]) : 0f;
                Vector3 c = Vector3.Lerp(path[seg], path[seg + 1], f);
                Vector3 t = (path[seg + 1] - path[seg]).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, t);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(Vector3.forward, t);
                side.Normalize();
                Vector3 up = Vector3.Cross(t, side);
                if ((l & 1) == 1)
                {
                    Vector3 s = side;
                    side = up;
                    up = -s;
                }
                int start = v.Count;
                for (int i = 0; i < ring; i++)
                {
                    // A stadium: two half circles joined by straight sides, in the link's plane (t, side).
                    float a = (float)i / ring * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * bend + Mathf.Sign(Mathf.Cos(a)) * straight / 2f;
                    float y = Mathf.Sin(a) * bend;
                    Vector3 centre = c + t * x + side * y;
                    Vector3 outward = (t * Mathf.Cos(a) + side * Mathf.Sin(a)).normalized;
                    for (int j = 0; j < sides; j++)
                    {
                        float b = (float)j / sides * Mathf.PI * 2f;
                        Vector3 dir = outward * Mathf.Cos(b) + up * Mathf.Sin(b);
                        v.Add(centre + dir * LinkWire);
                        n.Add(dir);
                        uv.Add(new Vector2((float)i / ring, (float)j / sides));
                    }
                }
                if (spikes)
                {
                    // Black metal: a small spike out of the middle of each long side of the link.
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        Spike(v, n, uv, tri, c + side * sgn * (bend + LinkWire * 0.6f), side * sgn, t, up);
                    }
                }
                for (int i = 0; i < ring; i++)
                {
                    int i2 = (i + 1) % ring;
                    for (int j = 0; j < sides; j++)
                    {
                        int j2 = (j + 1) % sides;
                        int p0 = start + i * sides + j, p1 = start + i2 * sides + j, p2 = start + i2 * sides + j2, p3 = start + i * sides + j2;
                        tri.Add(p0); tri.Add(p1); tri.Add(p2);
                        tri.Add(p0); tri.Add(p2); tri.Add(p3);
                    }
                }
            }
            Mesh mesh = new Mesh { name = "potatowright_links" };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // A four-sided spike (flat faces) standing on the link's outer side.
        // 10% bigger than the first try (the user, 2026-11-06: "10% bigger would be more noticeable").
        private const float SpikeLength = 0.0242f, SpikeBase = 0.0066f;

        private static void Spike(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri, Vector3 basePoint, Vector3 outward, Vector3 a, Vector3 b)
        {
            Vector3 tip = basePoint + outward * SpikeLength;
            Vector3[] corners =
            {
                basePoint + a * SpikeBase + b * SpikeBase,
                basePoint - a * SpikeBase + b * SpikeBase,
                basePoint - a * SpikeBase - b * SpikeBase,
                basePoint + a * SpikeBase - b * SpikeBase,
            };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = corners[i], p1 = corners[(i + 1) % 4];
                Vector3 normal = Vector3.Cross(p1 - p0, tip - p0).normalized;
                if (Vector3.Dot(normal, (p0 + p1) / 2f - basePoint) < 0f)
                {
                    normal = -normal;
                    Vector3 swap = p0; p0 = p1; p1 = swap;
                }
                int start = v.Count;
                v.Add(p0); v.Add(p1); v.Add(tip);
                n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
                tri.Add(start); tri.Add(start + 2); tri.Add(start + 1);
            }
        }

        // Thin boxes along the curve, about one per metre, on piece_nonsolid: aimed at and removed with the hammer,
        // walked through by everyone.
        private static void Colliders(GameObject parent, List<Vector3> points)
        {
            int layer = LayerMask.NameToLayer("piece_nonsolid");
            int from = 0;
            for (int i = 1; i < points.Count; i++)
            {
                bool last = i == points.Count - 1;
                if (!last && Vector3.Distance(points[from], points[i]) < 1f)
                {
                    continue;
                }
                Vector3 a = points[from], b = points[i];
                GameObject box = new GameObject("collider");
                box.layer = layer;
                box.transform.SetParent(parent.transform, false);
                box.transform.localPosition = (a + b) / 2f;
                box.transform.localRotation = Quaternion.LookRotation(b - a);
                BoxCollider c = box.AddComponent<BoxCollider>();
                c.size = new Vector3(0.15f, 0.15f, Vector3.Distance(a, b));
                from = i;
            }
        }

        // ---- Gjallarbrú, the rope bridge ----
        // A deck of planks across the curve, two hand ropes above its edges, and a short rope from each hand rope down to
        // the deck's edge every so often. The planks of each 8 m section are one mesh (one draw call a section).
        // The foot ropes run under the planks this far out from the middle (just inside the plank ends).
        internal const float FootOut = 0.64f;
        // The corner posts: square, this thick, from this far under the deck to this far above the hand rope.
        internal const float PostWidth = 0.14f, PostBelow = 0.35f, PostAbove = 0.15f;
        internal const float DeckWidth = 1.4f, PlankStep = 0.32f, PlankAlong = 0.24f, PlankThick = 0.05f, RailHeight = 0.95f, HangerStep = 1.28f;

        internal static void BridgeLook(GameObject parent, Vector3 end, Vector3 down, float sag, bool simple)
        {
            List<Vector3> curve = Points(Vector3.zero, end, down, sag, Mathf.Clamp(Mathf.CeilToInt(end.magnitude * 8f), 16, 520));
            Vector3 flat = Vector3.ProjectOnPlane(end, Vector3.up);
            Vector3 across = flat.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            List<Vector3> stations = Resample(curve, PlankStep);
            int sections = Mathf.Max(1, Mathf.CeilToInt(Length(curve) / SectionLength));
            Mesh cube = SwagPieces.PlankMesh;
            for (int c = 0; c < sections; c++)
            {
                GameObject section = Section(parent, c);
                int from = Cut(stations, c, sections), to = Cut(stations, c + 1, sections);
                if (cube)
                {
                    List<CombineInstance> planks = new List<CombineInstance>();
                    for (int i = from; i < to || (c == sections - 1 && i == to); i++)
                    {
                        Vector3 p = stations[i];
                        Vector3 along = (stations[Mathf.Min(i + 1, stations.Count - 1)] - stations[Mathf.Max(i - 1, 0)]).normalized;
                        Vector3 up = Vector3.Cross(along, across).normalized;
                        // Every plank a little different, as hand-cut planks are: a turn of up to 3 degrees and +-4 cm.
                        float wobble = Mathf.Sin(i * 12.9898f) * 3f;
                        float shift = Mathf.Sin(i * 78.233f) * 0.04f;
                        Quaternion r = Quaternion.LookRotation(along, up) * Quaternion.Euler(0f, wobble, 0f);
                        planks.Add(new CombineInstance
                        {
                            mesh = cube,
                            transform = Matrix4x4.TRS(p + across * shift - up * (PlankThick / 2f), r, new Vector3(DeckWidth, PlankThick, PlankAlong)),
                        });
                    }
                    Mesh deck = new Mesh { name = "potatowright_bridge_deck" };
                    deck.CombineMeshes(planks.ToArray(), true, true);
                    GameObject go = new GameObject("deck");
                    go.transform.SetParent(section.transform, false);
                    go.layer = parent.layer;
                    go.AddComponent<MeshFilter>().sharedMesh = deck;
                    MeshRenderer mr = go.AddComponent<MeshRenderer>();
                    if (SwagPieces.PlankWood) mr.sharedMaterial = SwagPieces.PlankWood;
                }
            }
            // A wooden post at each corner of the bridge that the hand ropes are tied to (the user, 2026-12-05: "The ends
            // should have a wooden post"). It stands just outside the plank ends, from a little under the deck to just
            // above the hand rope, so the rope ends inside the post.
            if (cube)
            {
                List<CombineInstance> posts = new List<CombineInstance>();
                foreach (Vector3 p in new[] { curve[0], curve[curve.Count - 1] })
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float bottom = -PostBelow, top = RailHeight + PostAbove;
                        Vector3 centre = p + across * side * (DeckWidth / 2f + PostWidth / 2f + 0.01f) + Vector3.up * ((bottom + top) / 2f);
                        posts.Add(new CombineInstance
                        {
                            mesh = cube,
                            // Sized from the mesh's own bounds, so the post comes out right whatever size the borrowed mesh is.
                            transform = Matrix4x4.TRS(centre, Quaternion.LookRotation(across, Vector3.up), Vector3.one)
                                * Matrix4x4.Scale(new Vector3(PostWidth / Mathf.Max(cube.bounds.size.x, 0.001f), (top - bottom) / Mathf.Max(cube.bounds.size.y, 0.001f), PostWidth / Mathf.Max(cube.bounds.size.z, 0.001f)))
                                * Matrix4x4.Translate(-cube.bounds.center),
                        });
                    }
                }
                Mesh postMesh = new Mesh { name = "potatowright_bridge_posts" };
                postMesh.CombineMeshes(posts.ToArray(), true, true);
                GameObject postGo = new GameObject("posts");
                postGo.transform.SetParent(parent.transform, false);
                postGo.layer = parent.layer;
                postGo.AddComponent<MeshFilter>().sharedMesh = postMesh;
                MeshRenderer pr = postGo.AddComponent<MeshRenderer>();
                if (SwagPieces.PlankWood) pr.sharedMaterial = SwagPieces.PlankWood;
            }
            // The hand ropes: the deck's curve raised to rail height at each edge.
            foreach (float side in new[] { -1f, 1f })
            {
                List<Vector3> rail = new List<Vector3>(curve.Count);
                foreach (Vector3 p in curve) rail.Add(p + across * side * (DeckWidth / 2f + 0.04f) + Vector3.up * RailHeight);
                if (simple) TubeObject(parent, "rail_far", Tube(Resample(rail, FarSpacing), FarSides, false, RopeRadius * 1.3f));
                else RopeWithPlainFar(parent, rail);
                // The foot rope: a rope along the underside of the planks near each edge, which the planks rest on and the
                // hangers come down to (the user, 2026-12-05: "Add another rope spanning the bottom").
                List<Vector3> footRope = new List<Vector3>(curve.Count);
                for (int i = 0; i < curve.Count; i++)
                {
                    Vector3 along = (curve[Mathf.Min(i + 1, curve.Count - 1)] - curve[Mathf.Max(i - 1, 0)]).normalized;
                    Vector3 up = Vector3.Cross(along, across).normalized;
                    footRope.Add(curve[i] + across * side * FootOut - up * (PlankThick + RopeRadius * 0.9f));
                }
                if (simple) TubeObject(parent, "foot_far", Tube(Resample(footRope, FarSpacing), FarSides, false, RopeRadius * 1.3f));
                else RopeWithPlainFar(parent, footRope);
                if (simple) continue;
                // The hangers: straight ropes from the hand rope down to the deck's edge.
                List<Vector3> feet = Resample(curve, HangerStep);
                List<CombineInstance> hangers = new List<CombineInstance>();
                for (int i = 0; i < feet.Count; i++)
                {
                    // From the hand rope down past the plank ends to the foot rope under them, so the ropes are tied
                    // together (the user, 2026-12-05: "Rope needs connecting").
                    Vector3 foot = feet[i] + across * side * FootOut - Vector3.up * (PlankThick + RopeRadius * 0.9f);
                    Vector3 edge = feet[i] + across * side * (DeckWidth / 2f + RopeRadius);
                    Vector3 top = feet[i] + across * side * (DeckWidth / 2f + 0.04f) + Vector3.up * RailHeight;
                    hangers.Add(new CombineInstance { mesh = Tube(new List<Vector3> { foot, edge, Vector3.Lerp(edge, top, 0.5f), top }, FarSides, false, RopeRadius * 0.8f), transform = Matrix4x4.identity });
                }
                Mesh hangerMesh = new Mesh { name = "potatowright_bridge_hangers" };
                hangerMesh.CombineMeshes(hangers.ToArray(), true, true);
                TubeObject(parent, "hangers", hangerMesh);
            }
        }

        // Walkable: boxes along the deck on the piece's own layer (solid, like a floor; the hammer aims at it). Thin boxes
        // at rail height keep players from walking off the side.
        private static void BridgeColliders(GameObject parent, List<Vector3> points)
        {
            Vector3 end = points[points.Count - 1];
            Vector3 flat = Vector3.ProjectOnPlane(end, Vector3.up);
            Vector3 across = flat.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            int layer = parent.transform.parent != null ? parent.transform.parent.gameObject.layer : parent.layer;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 a = points[i - 1], b = points[i];
                Vector3 along = (b - a).normalized;
                Vector3 up = Vector3.Cross(along, across).normalized;
                GameObject box = new GameObject("deck_collider");
                box.layer = layer;
                box.transform.SetParent(parent.transform, false);
                box.transform.localPosition = (a + b) / 2f - up * (PlankThick / 2f);
                box.transform.localRotation = Quaternion.LookRotation(along, up);
                box.AddComponent<BoxCollider>().size = new Vector3(DeckWidth, PlankThick, Vector3.Distance(a, b) + 0.02f);
                foreach (float side in new[] { -1f, 1f })
                {
                    GameObject rail = new GameObject("rail_collider");
                    rail.layer = layer;
                    rail.transform.SetParent(parent.transform, false);
                    rail.transform.localPosition = (a + b) / 2f + across * side * (DeckWidth / 2f + 0.04f) + Vector3.up * (RailHeight / 2f);
                    rail.transform.localRotation = Quaternion.LookRotation(along, Vector3.up);
                    rail.AddComponent<BoxCollider>().size = new Vector3(0.08f, RailHeight, Vector3.Distance(a, b) + 0.02f);
                }
            }
        }

        // Owner only: both ends still touch something solid. Ends in areas not loaded yet count as held.
        private void CheckEnds()
        {
            if (m_nview == null || !m_nview.IsValid() || !m_nview.IsOwner() || m_sag < 0f || Time.time - m_start < 10f)
            {
                return;
            }
            if (ZNetScene.instance == null || ZNetScene.instance.OutsideActiveArea(transform.position) || ZoneSystem.instance == null || ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoBuildingFall))
            {
                return;
            }
            // On a ship (Build On Ship): wait until it has been parented to its ship, and give it the usual grace again
            // whenever its parent changes, so ends aren't tested while the ship and its pieces are still loading.
            if (!m_parentKnown || transform.parent != m_lastParent)
            {
                m_parentKnown = true;
                m_lastParent = transform.parent;
                m_start = Time.time;
                m_misses = 0;
                Ship parentShip = GetComponentInParent<Ship>();
                if (parentShip != null)
                {
                    Plugin.Debug("Swag " + name + " rides the ship " + parentShip.name + " at " + parentShip.transform.InverseTransformPoint(transform.position));
                }
                return;
            }
            Ship ship = GetComponentInParent<Ship>();
            if (ship == null && !string.IsNullOrEmpty(m_nview.GetZDO().GetString(ShipParentKey)))
            {
                return;
            }
            if (ship != null)
            {
                // A moving ship's colliders can be a physics step behind their transforms.
                Physics.SyncTransforms();
            }
            Vector3 a = transform.position, b = transform.TransformPoint(m_end);
            bool heldA = Held(a), heldB = Held(b);
            if (heldA && heldB)
            {
                m_misses = 0;
                return;
            }
            m_misses++;
            Plugin.Debug("Swag " + name + ": end " + (heldA ? "B" : "A") + " holds nothing (" + m_misses + ")");
            if (m_misses >= 2 && m_wear != null)
            {
                Plugin.Debug("Swag " + name + " falls: an end lost what it hung from.");
                m_wear.Remove();
            }
        }

        private static bool Held(Vector3 point)
        {
            if (Physics.OverlapSphereNonAlloc(point, 0.15f, s_hits, s_holdMask, QueryTriggerInteraction.Ignore) > 0)
            {
                return true;
            }
            return !ZNetScene.instance.IsAreaReady(point);
        }
    }

    // The two clicks and the wheel.
    [HarmonyPatch]
    internal static class SwagPlacing
    {
        private static bool s_hasFirst;
        // The first end is set: the wheel sets the sag (the camera keeps its zoom then: WheelNoZoom).
        internal static bool Choosing => s_hasFirst;
        private static Vector3 s_first;
        // The first end on a ship (Build On Ship): kept in the ship's own space so it moves with the ship.
        private static Ship s_firstShip;
        private static bool s_firstOnShip;
        private static Vector3 s_firstLocal;
        private static string s_firstPiece;
        private static float s_sag = 0.15f;
        private static float s_wheel;
        private static Vector3 s_end;
        private static float s_length;
        private const float SagStep = 0.02f, SagMax = 0.6f;

        internal static void Cancel(Player player, bool tell)
        {
            if (!s_hasFirst)
            {
                return;
            }
            s_hasFirst = false;
            s_firstShip = null;
            s_firstOnShip = false;
            if (tell && player != null)
            {
                player.Message(MessageHud.MessageType.Center, "$potatowright_swag_cancel");
            }
            Plugin.Debug("Swag: first end dropped");
        }

        // The ship under the aim, if any: the ship itself or a piece Build On Ship has parented to it. The game's own
        // placement ray and mask (it includes vehicle).
        private static Ship ShipUnderAim(Player player)
        {
            if (GameCamera.instance == null)
            {
                return null;
            }
            Transform cam = GameCamera.instance.transform;
            return Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 50f, player.m_placeRayMask) ? hit.collider.GetComponentInParent<Ship>() : null;
        }

        private static Swag GhostSwag(Player player)
        {
            return (player != null && player.m_placementGhost != null) ? player.m_placementGhost.GetComponent<Swag>() : null;
        }

        // Bridge ends snap to the middle of an edge as well as to corners (the user, 2026-12-05: "it needs to snap
        // better"): a floor's snap points are its corners, so a bridge snapped by its middle to a corner hung half off the
        // floor. Candidates are every snap point near the aim plus the midpoint of each pair of snap points at the same
        // height up to 2.1 m apart (a floor's edges, and the joins of floors side by side); the one nearest the aim point
        // within 1 m wins. Shift (the game's no-snap key) keeps the free aim.
        private static readonly List<Piece> s_snapPieces = new List<Piece>();
        private static readonly List<Transform> s_snapPoints = new List<Transform>();
        private static Vector3 BridgeSnap(Player player, Vector3 placed)
        {
            if (ZInput.GetButton("AltPlace") || ZInput.GetButton("JoyAltPlace") || player.m_placementMarkerInstance == null || !player.m_placementMarkerInstance.activeSelf)
            {
                return placed;
            }
            Vector3 aim = player.m_placementMarkerInstance.transform.position;
            s_snapPieces.Clear();
            s_snapPoints.Clear();
            // The game's own search (pieces whose colliders are within 3 m of the aim), so a big piece counts however far
            // its origin is.
            Piece.GetSnapPoints(aim, 3f, s_snapPoints, s_snapPieces);
            Vector3 best = placed;
            float bestDistance = 1f;
            for (int i = 0; i < s_snapPoints.Count; i++)
            {
                Vector3 a = s_snapPoints[i].position;
                Consider(a, aim, ref best, ref bestDistance);
                for (int j = i + 1; j < s_snapPoints.Count; j++)
                {
                    Vector3 b = s_snapPoints[j].position;
                    if (Mathf.Abs(a.y - b.y) < 0.05f && (a - b).sqrMagnitude < 2.1f * 2.1f) Consider((a + b) / 2f, aim, ref best, ref bestDistance);
                }
            }
            if (best != placed && best != s_lastSnap)
            {
                s_lastSnap = best;
                Plugin.Debug("Bridge snap: aim " + aim.ToString("F2") + ", game " + placed.ToString("F2") + " -> " + best.ToString("F2") + " (" + s_snapPoints.Count + " snap points near)");
            }
            return best;
        }

        private static Vector3 s_lastSnap;

        // Lintel ends go to the middle of a Valgrind pillar's top wherever the pillar is aimed at (its top, its face or
        // its side), so a lintel always sits square on its pillars (the user, 2026-12-06: "Snapping still is an issue").
        // Shift (the game's no-snap key) keeps the free aim.
        private static Vector3 PillarSnap(Player player, Vector3 placed)
        {
            if (ZInput.GetButton("AltPlace") || ZInput.GetButton("JoyAltPlace") || GameCamera.instance == null)
            {
                return placed;
            }
            Transform cam = GameCamera.instance.transform;
            if (!Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 50f, player.m_placeRayMask))
            {
                return placed;
            }
            Piece piece = hit.collider.GetComponentInParent<Piece>();
            if (piece == null || !piece.name.StartsWith(PortcullisPiece.PillarName))
            {
                return placed;
            }
            Vector3 top = piece.transform.position + piece.transform.up * PortcullisPiece.PillarH;
            if (top != s_lastPillar)
            {
                s_lastPillar = top;
                Plugin.Debug("Lintel snap: pillar " + piece.name + " top " + top.ToString("F2") + " (aim hit " + hit.point.ToString("F2") + ")");
            }
            return top;
        }

        private static Vector3 s_lastPillar;

        private static void Consider(Vector3 candidate, Vector3 aim, ref Vector3 best, ref float bestDistance)
        {
            float d = Vector3.Distance(candidate, aim);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = candidate;
            }
        }

        // Second end: the game has put the ghost at the aim point (snapped); move it to the first end, facing the second,
        // draw the swag between them, and check the first end too (ward, no-build zones) and the length.
        [HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
        [HarmonyPostfix]
        private static void UpdatePlacementGhost_Postfix(Player __instance)
        {
            if (__instance != Player.m_localPlayer)
            {
                return;
            }
            Swag swag = GhostSwag(__instance);
            if (swag == null)
            {
                return;
            }
            GameObject ghost = __instance.m_placementGhost;
            if (swag.m_kind == SwagPieces.Bridge && ghost.activeSelf)
            {
                ghost.transform.position = BridgeSnap(__instance, ghost.transform.position);
            }
            if (swag.m_kind == SwagPieces.Lintel && ghost.activeSelf)
            {
                ghost.transform.position = PillarSnap(__instance, ghost.transform.position);
            }
            if (!s_hasFirst || !ghost.activeSelf)
            {
                swag.Preview(new Vector3(0f, -0.3f, 0f), 0f);
                return;
            }
            if (s_firstShip != null)
            {
                s_first = s_firstShip.transform.TransformPoint(s_firstLocal);
            }
            // Upright for the world, or for the ship the swag will ride (Build On Ship attaches it to the ship under the
            // second end), facing the second end.
            Ship ship = ShipUnderAim(__instance) ?? s_firstShip;
            Vector3 up = (ship != null) ? ship.transform.up : Vector3.up;
            Vector3 b = ghost.transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(b - s_first, up);
            Quaternion rot = (flat.sqrMagnitude > 0.0001f) ? Quaternion.LookRotation(flat, up) : ((ship != null) ? ship.transform.rotation : Quaternion.identity);
            ghost.transform.position = s_first;
            ghost.transform.rotation = rot;
            s_end = Quaternion.Inverse(rot) * (b - s_first);
            if (swag.m_kind == SwagPieces.Lintel)
            {
                // Level, at the first pillar's height.
                s_end = new Vector3(0f, 0f, flat.magnitude);
            }
            s_length = s_end.magnitude;
            swag.Preview(s_end, s_sag);
            if (__instance.m_placementStatus == Player.PlacementStatus.Valid)
            {
                if (Location.IsInsideNoBuildLocation(s_first))
                {
                    __instance.m_placementStatus = Player.PlacementStatus.NoBuildZone;
                }
                else if (!PrivateArea.CheckAccess(s_first, 0f, false, false))
                {
                    __instance.m_placementStatus = Player.PlacementStatus.PrivateZone;
                }
                else if (s_length > SwagPieces.MaxFor(swag.m_kind) || s_length < SwagPieces.MinFor(swag.m_kind))
                {
                    __instance.m_placementStatus = Player.PlacementStatus.Invalid;
                }
                else if (ShipUnderAim(__instance) != s_firstShip)
                {
                    // One end on a ship and the other off it (or on another ship): the ship moves and the swag can't.
                    __instance.m_placementStatus = Player.PlacementStatus.Invalid;
                }
                __instance.SetPlacementGhostValid(__instance.m_placementStatus == Player.PlacementStatus.Valid);
            }
            swag.SetInvalid(__instance.m_placementStatus != Player.PlacementStatus.Valid);
        }

        // The wheel sets the sag while the second end is being chosen; the first end is dropped when the build menu
        // opens, another piece is chosen, or the player walks far from it.
        [HarmonyPatch(typeof(Player), "UpdatePlacement")]
        [HarmonyPostfix]
        private static void UpdatePlacement_Postfix(Player __instance, bool takeInput)
        {
            if (__instance != Player.m_localPlayer || !s_hasFirst)
            {
                return;
            }
            if (s_firstShip != null)
            {
                s_first = s_firstShip.transform.TransformPoint(s_firstLocal);
            }
            else if (s_firstOnShip)
            {
                // The ship the first end was on is gone.
                Cancel(__instance, true);
                return;
            }
            Piece selected = __instance.InPlaceMode() ? __instance.GetSelectedPiece() : null;
            if (selected == null || selected.name != s_firstPiece || Hud.IsPieceSelectionVisible() || Vector3.Distance(__instance.transform.position, s_first) > SwagPieces.LongestMax + 10f)
            {
                Cancel(__instance, true);
                return;
            }
            if (!takeInput || (GhostSwag(__instance) is Swag lintel && lintel.m_kind == SwagPieces.Lintel))
            {
                return;
            }
            s_wheel += ZInput.GetMouseScrollWheel();
            int notches = 0;
            while (s_wheel > __instance.m_scrollAmountThreshold) { s_wheel -= __instance.m_scrollAmountThreshold; notches--; }
            while (s_wheel < -__instance.m_scrollAmountThreshold) { s_wheel += __instance.m_scrollAmountThreshold; notches++; }
            if (notches != 0)
            {
                s_wheel = 0f;
                Swag ghostSwag = GhostSwag(__instance);
                s_sag = Mathf.Clamp(s_sag + notches * SagStep, 0f, ghostSwag != null && ghostSwag.m_kind == SwagPieces.Bridge ? SwagPieces.BridgeSagMax : SagMax);
                __instance.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$potatowright_swag_sag") + " " + Mathf.RoundToInt(s_sag * 100f) + "%  " + s_length.ToString("0.0") + " m");
            }
        }

        // First click: keep the first end, take nothing. Second click: let the game place the piece at the first end.
        [HarmonyPatch(typeof(Player), "TryPlacePiece")]
        [HarmonyPrefix]
        private static bool TryPlacePiece_Prefix(Player __instance, Piece piece, ref bool __result)
        {
            if (__instance != Player.m_localPlayer || piece == null || piece.GetComponent<Swag>() == null)
            {
                return true;
            }
            if (!s_hasFirst)
            {
                __instance.UpdatePlacementGhost(true);
                if (__instance.m_placementStatus != Player.PlacementStatus.Valid || __instance.m_placementGhost == null)
                {
                    return true;
                }
                s_hasFirst = true;
                s_first = __instance.m_placementGhost.transform.position;
                s_firstShip = ShipUnderAim(__instance);
                s_firstOnShip = s_firstShip != null;
                s_firstLocal = s_firstOnShip ? s_firstShip.transform.InverseTransformPoint(s_first) : Vector3.zero;
                s_firstPiece = piece.name;
                s_wheel = 0f;
                Swag first = piece.GetComponent<Swag>();
                if (first.m_kind == SwagPieces.Bridge) s_sag = Mathf.Min(s_sag, SwagPieces.BridgeSagMax);
                __instance.Message(MessageHud.MessageType.Center, first.m_kind == SwagPieces.Lintel ? "$potatowright_span_first" : "$potatowright_swag_first");
                Plugin.Debug("Swag " + piece.name + ": first end at " + s_first + (s_firstOnShip ? " on the ship " + s_firstShip.name + " at " + s_firstLocal : ""));
                __result = false;
                return false;
            }
            __instance.UpdatePlacementGhost(true);
            float max = SwagPieces.MaxFor(piece.GetComponent<Swag>().m_kind);
            if (s_length > max)
            {
                __instance.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$potatowright_swag_toolong") + " " + max.ToString("0") + " m");
                __result = false;
                return false;
            }
            if (s_length < SwagPieces.MinFor(piece.GetComponent<Swag>().m_kind))
            {
                __instance.Message(MessageHud.MessageType.Center, "$potatowright_swag_tooshort");
                __result = false;
                return false;
            }
            // A swag is one rigid piece: from a ship to land (or another ship) the ship rocks and drifts away from it (the
            // user, 2026-12-08: the bridge "connected between a ship and land, but then immediately detached from the boat").
            if (ShipUnderAim(__instance) != s_firstShip)
            {
                __instance.Message(MessageHud.MessageType.Center, "$potatowright_swag_oneship");
                __result = false;
                return false;
            }
            Swag.s_pending = true;
            Swag.s_pendingEnd = s_end;
            Swag.s_pendingSag = piece.GetComponent<Swag>().m_kind == SwagPieces.Lintel ? 0f : s_sag;
            return true;
        }

        [HarmonyPatch(typeof(Player), "TryPlacePiece")]
        [HarmonyPostfix]
        private static void TryPlacePiece_Postfix(Player __instance, Piece piece, bool __result)
        {
            if (__instance != Player.m_localPlayer || piece == null || piece.GetComponent<Swag>() == null)
            {
                return;
            }
            if (__result)
            {
                s_hasFirst = false;
                s_firstShip = null;
                s_firstOnShip = false;
            }
            Swag.s_pending = false;
        }
    }
}
