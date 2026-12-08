// Valgrind, the portcullis (PotatoWright 1.2.0; the user, 2026-12-03). Named after the barred gate before Valhalla
// (Grímnismál 22). Historical model: the oak portcullises of the Byward Tower (Tower of London) and Bodiam Castle.
// - Modular (the user, 2026-12-03: "If you made it with pieces, can it be modular?", "As long or short as people want
//   it."): three pieces that snap together. Valgrind pillar (a stone pillar with a lever in its slit), Valgrind lintel
//   (a 2 m stone section; sections in a row hide the raised gate) and Valgrind portcullis (a 2 m gate section, two
//   leaves). Gate sections snap side by side and to the pillars' sides, so a gateway can be 2, 4, 6... m wide; the
//   lintel sections span it and the pillars. Each piece is a model ("don't code the gate- get an object"): the 2 m
//   sections are cut from the Meshy gate and lintel between two bars, so they repeat without a seam.
// - E on a gate section or on a pillar's lever works the whole row of gate sections together (ward rules apply). Raising is slow (the hidden winch), lowering is quick (it drops). The state is
//   the ZDO's int (ZDOVars.s_state, like doors), so everyone sees it and it is kept across restarts.
// Saved in worlds: never rename the prefabs.
using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace PotatoWright
{
    internal static class PortcullisPiece
    {
        internal const string Name = "PotatoWright_Valgrind", PillarName = "PotatoWright_ValgrindPillar", SpanName = "PotatoWright_ValgrindSpan";

        // Sizes (metres) of the models. A gate section's origin is the middle of its foot, front at +z, in line with the
        // pillars' centres (they snap at the pillars' side centres).
        // Whole metres, like the game's stone (the user, 2026-12-07: the height "is off" next to stone building): the
        // models are stretched from their own 3.576 m and 1.756 m to 4 m and 2 m.
        internal const float PillarW = 1f, PillarH = 4f, PillarD = 1f;
        internal const float PillarModelH = 3.576f, PillarModelD = 0.982f;
        internal const float BlockH = 2f, BlockD = PillarD;
        internal const float SectionW = 2f, PassHeight = PillarH;
        internal const float Height = PillarH + BlockH;
        internal const float FrontFace = PillarD / 2f;
        // Two leaves so the gate fits the lintel when raised: the lower one (with the spikes) behind, the upper one in
        // front. Raising, the lower leaf climbs alone until it catches the upper one, then both go up into the lintel.
        internal const float GateWidth = SectionW, LeafDepth = 0.13f;
        internal const float LeafHeight = (PassHeight + 0.04f) / 2f;
        internal const float HighZ = FrontFace - 0.04f - LeafDepth / 2f, LowZ = HighZ - LeafDepth - 0.01f;
        internal const float HighRest = PassHeight + 0.04f - LeafHeight, RaisedBottom = Height - 0.03f - LeafHeight;
        internal const float LowTop = HighRest - 0.006f;
        internal const float LowTravel = RaisedBottom, HighTravel = RaisedBottom - HighRest;
        // The lever (a Meshy model: iron bar, pivot ring, oak grip) belongs to the pillar (the user: the lever "was attached
        // to the portcullis"): its ring on a pin inside the pillar's slit, the bar out of the slit. It works the nearest
        // portcullis and swings with it: up when the gate is down, down when it is raised.
        internal const float LeverY = PillarH * 0.46f, LeverZ = FrontFace - 0.14f, LeverUp = -35f, LeverDown = 35f;
        // Brightness of each model's material. The pillar and lintel textures already carry the game's stone colour (its
        // stone texture times the stone materials' 0.79), so they stay as painted; the two leaves are matched to each other.
        internal const float PillarTone = 1f, BlockTone = 1f, LowTone = 0.9f, HighTone = 1.05f;

        internal static void Create()
        {
            Pillar();
            SwagPieces.ValgrindLintel();
            Gate();
        }

        private static CustomPiece Start(string name, string title, RequirementConfig[] cost, out GameObject prefab)
        {
            CustomPiece custom = new CustomPiece(name, "stone_wall_4x2", new PieceConfig
            {
                Name = "$" + title,
                Description = "$" + title + "_description",
                PieceTable = "Hammer",
                Category = "Building",
                CraftingStation = "piece_stonecutter",
                Requirements = cost,
            });
            prefab = custom.PiecePrefab;
            if (!prefab)
            {
                Debug.LogWarning(Plugin.Tag + " stone_wall_4x2 not found; no " + name + ".");
                return null;
            }
            foreach (Transform child in prefab.transform.Cast<Transform>().ToList())
            {
                Object.DestroyImmediate(child.gameObject);
            }
            foreach (Collider c in prefab.GetComponents<Collider>())
            {
                Object.DestroyImmediate(c);
            }
            Piece piece = prefab.GetComponent<Piece>();
            if (piece) piece.m_comfort = 0;
            prefab.AddComponent<ShipSteady>();
            return custom;
        }

        // The body that WearNTear shows. Its centre of mass is set to the middle of the piece: with it left at the pivot (a
        // piece's foot), the game's support check found no support under the centre and broke the piece as soon as it
        // was placed (test-c: "They broke as soon as they were placed on a stone floor").
        // Iron rules for support (the game's stone needs 100 support, more than a wood floor can give, so stone pieces broke
        // on wood: the user, 2026-12-08). Iron stands on any floor and carries a long lintel between two pillars.
        private static GameObject Body(GameObject prefab, float height, WearNTear.MaterialType material = WearNTear.MaterialType.Iron)
        {
            GameObject body = new GameObject("New");
            body.layer = prefab.layer;
            body.transform.SetParent(prefab.transform, false);
            WearNTear wear = prefab.GetComponent<WearNTear>();
            if (wear)
            {
                wear.m_new = body;
                wear.m_worn = body;
                wear.m_broken = body;
                wear.m_wet = null;
                wear.m_fragmentRoots = null;
                wear.m_autoCreateFragments = false;
                wear.m_comOffset = new Vector3(0f, height / 2f, 0f);
                wear.m_materialType = material;
            }
            return body;
        }

        // Pillar: origin at the middle of its foot.
        private static void Pillar()
        {
            CustomPiece custom = Start(PillarName, "piece_potatowright_valgrind_pillar", new[] { new RequirementConfig("Stone", 12, 0, true) }, out GameObject prefab);
            if (custom == null) return;
            Mesh mesh = Assets.LoadMesh("valgrind_pillar");
            if (!mesh) return;
            GameObject body = Body(prefab, PillarH);
            Collider(body, new Vector3(0f, PillarH / 2f, 0f), new Vector3(PillarW, PillarH, PillarD));
            // A Meshy model of big rough stones (the user, 2026-12-05: the old textures were "very broken" and the game's
            // own block "terrible"; "Small brickwork won't really match"), slimmed to 9k triangles with a 2048 bake.
            Model(body, "model", mesh, new PieceLook("valgrind_pillar", PillarTone, 0f, "ironchest", null, 0f).Material, Vector3.zero,
                new Vector3(1f, PillarH / PillarModelH, PillarD / PillarModelD));
            Box(prefab, PillarW, PillarH, PillarD, 0f);
            Snap(prefab, Vector3.zero);
            Snap(prefab, new Vector3(0f, PillarH, 0f));
            // Side centres: gate sections and lintel sections line up with these.
            foreach (float x in new[] { -PillarW / 2f, PillarW / 2f })
            {
                Snap(prefab, new Vector3(x, 0f, 0f));
                Snap(prefab, new Vector3(x, PillarH, 0f));
            }
            Handle(prefab, "handle");
            // The back slit gets its own lever (the user, 2026-12-08: "Just do another lever"): either one works the gate.
            Handle(prefab, "handle_back");
            prefab.AddComponent<ValgrindLever>();
            Icon(prefab);
            PieceManager.Instance.AddPiece(custom);
        }

        // A gate section (2 m): two leaf models on kinematic bodies (so their colliders push and carry).
        private static void Gate()
        {
            CustomPiece custom = Start(Name, "piece_potatowright_valgrind", new[] { new RequirementConfig("FineWood", 6, 0, true), new RequirementConfig("Iron", 3, 0, true) }, out GameObject prefab);
            if (custom == null) return;
            Mesh low = Assets.LoadMesh("valgrind_leaf_low"), high = Assets.LoadMesh("valgrind_leaf_high");
            if (!low || !high) return;
            // Iron rules for support (like the game's iron gate): it hangs between the pillars and its neighbours. The
            // leaves are on rigidbodies, which the support check skips, so a still beam in the lintel's groove (above the
            // passage) gives the section its hold on the pillars, the next section and the lintel.
            GameObject body = Body(prefab, PassHeight, WearNTear.MaterialType.Iron);
            // The gate hangs from the pillars and lintel but holds nothing up itself: with it giving support, a lintel and
            // the gate under it held each other up after the pillars were gone (the user: "portion didn't break when
            // support was removed").
            WearNTear wear = prefab.GetComponent<WearNTear>();
            if (wear) wear.m_supports = false;
            Collider(body, new Vector3(0f, PassHeight + 0.1f, (LowZ + HighZ) / 2f), new Vector3(SectionW, 0.2f, 0.3f));
            Leaf(prefab, "gate_low", LowZ, low, new PieceLook("valgrind_leaf_low", LowTone, -1f).Material);
            Leaf(prefab, "gate_high", HighZ, high, new PieceLook("valgrind_leaf_high", HighTone, -1f).Material);
            foreach (float x in new[] { -SectionW / 2f, SectionW / 2f })
            {
                Snap(prefab, new Vector3(x, 0f, 0f));
                Snap(prefab, new Vector3(x, PillarH, 0f));
            }
            Valgrind gate = prefab.AddComponent<Valgrind>();
            gate.m_raiseSound = PrefabManager.Instance.GetPrefab("sfx_metalgate_open");
            gate.m_dropSound = PrefabManager.Instance.GetPrefab("sfx_metalgate_close");
            Icon(prefab);
            PieceManager.Instance.AddPiece(custom);
        }

        // A leaf model (converted: centred on x and z, standing on y = 0, x = GateWidth) stretched to the leaf's height.
        private static void Leaf(GameObject prefab, string name, float z, Mesh mesh, Material material)
        {
            GameObject leaf = new GameObject(name);
            leaf.layer = prefab.layer;
            leaf.transform.SetParent(prefab.transform, false);
            leaf.transform.localPosition = new Vector3(0f, name == "gate_low" ? 0f : HighRest, z);
            Rigidbody rb = leaf.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            Vector3 size = mesh.bounds.size;
            // The low leaf's top bar ends just under the high leaf's bottom bar, so the two halves close bar on bar without
            // touching (the user: "gate needs to barely not touch it's counterpart").
            float top = name == "gate_low" ? LowTop : LeafHeight;
            Vector3 scale = new Vector3(GateWidth / Mathf.Max(0.01f, size.x), top / Mathf.Max(0.01f, mesh.bounds.max.y), LeafDepth / Mathf.Max(0.01f, size.z));
            Model(leaf, "model", mesh, material, Vector3.zero, scale);
            Collider(leaf, new Vector3(0f, top / 2f, 0f), new Vector3(GateWidth, top, LeafDepth));
        }

        // The lever model with its ring at the pivot; a collider so E works on the lever too.
        private static void Handle(GameObject prefab, string name)
        {
            bool back = name == "handle_back";
            GameObject handle = new GameObject(name);
            handle.layer = prefab.layer;
            handle.transform.SetParent(prefab.transform, false);
            handle.transform.localPosition = new Vector3(0f, LeverY, back ? -LeverZ : LeverZ);
            handle.transform.localRotation = ValgrindLever.Turn(back, LeverUp);
            Mesh mesh = Assets.LoadMesh("valgrind_lever");
            if (!mesh) return;
            // The model lies along its x with the ring at x = -0.38 and the grip across its z: turned so the bar points out
            // of the slit (+z) and the grip lies along the wall.
            GameObject model = new GameObject("model");
            model.layer = prefab.layer;
            model.transform.SetParent(handle.transform, false);
            model.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            model.transform.localPosition = new Vector3(0f, -0.066f, 0.38f);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = new PieceLook("valgrind_lever", 1f, -1f).Material;
            BoxCollider box = model.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.066f, 0f);
            box.size = new Vector3(0.9f, 0.14f, 0.57f);
        }

        // The pillar's lever slit: 10 cm wide, its back wall this far in front of the pillar's middle (the lever's ring at
        // LeverZ sits in it).
        internal const float SlitW = 0.1f, SlitBack = 0.2f;

        private static Bounds Block(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            Bounds b = new Bounds();
            b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            return b;
        }

        // One mesh of the game's stone_wall_1x1 block stretched to fill each box, with the game's own stone materials, so
        // the stone is the game's own (sharp, no holes, the same as the stone walls beside it). False if the game's block
        // can't be found.
        private static Mesh s_stoneMesh;
        private static Material[] s_stoneMaterials;
        private static Matrix4x4 s_stoneToRoot;
        private static bool GameStone(GameObject body, Bounds[] boxes)
        {
            if (s_stoneMesh == null)
            {
                GameObject wall = PrefabManager.Instance.GetPrefab("stone_wall_1x1");
                Transform look = wall ? wall.transform.Find("New") : null;
                MeshFilter filter = look ? look.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh && f.GetComponent<MeshRenderer>()).OrderByDescending(f => f.sharedMesh.vertexCount).FirstOrDefault() : null;
                if (filter == null)
                {
                    Plugin.Log.LogWarning("Valgrind: the game's stone_wall_1x1 block wasn't found; using the old stone models.");
                    return false;
                }
                s_stoneMesh = filter.sharedMesh;
                s_stoneMaterials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                s_stoneToRoot = wall.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Plugin.Debug("Valgrind stone: " + s_stoneMesh.name + " (" + s_stoneMesh.subMeshCount + " parts, " + s_stoneMaterials.Length + " materials)");
            }
            // The block is a 1 m cube round the wall's origin (its snap points are at +-0.5 m); its rough faces bulge a few
            // centimetres past that, as on the game's own walls, so neighbouring blocks close up without gaps.
            Bounds own = new Bounds(Vector3.zero, Vector3.one);
            int parts = s_stoneMesh.subMeshCount;
            CombineInstance[] perPart = new CombineInstance[parts];
            for (int s = 0; s < parts; s++)
            {
                CombineInstance[] each = new CombineInstance[boxes.Length];
                for (int i = 0; i < boxes.Length; i++)
                {
                    Vector3 scale = new Vector3(boxes[i].size.x / Mathf.Max(own.size.x, 0.001f), boxes[i].size.y / Mathf.Max(own.size.y, 0.001f), boxes[i].size.z / Mathf.Max(own.size.z, 0.001f));
                    each[i] = new CombineInstance
                    {
                        mesh = s_stoneMesh,
                        subMeshIndex = s,
                        // Every other block turned round or upside down, so the same stone doesn't show twice in a row.
                        transform = Matrix4x4.Translate(boxes[i].center) * Matrix4x4.Scale(scale) * Matrix4x4.Rotate(Quaternion.Euler(0f, (i & 1) * 180f, ((i >> 1) & 1) * 180f)) * Matrix4x4.Translate(-own.center) * s_stoneToRoot,
                    };
                }
                Mesh part = new Mesh();
                part.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                part.CombineMeshes(each, true, true);
                perPart[s] = new CombineInstance { mesh = part, transform = Matrix4x4.identity };
            }
            Mesh mesh = new Mesh { name = "potatowright_valgrind_stone" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(perPart, false, false);
            mesh.RecalculateBounds();
            GameObject go = new GameObject("stone");
            go.layer = body.layer;
            go.transform.SetParent(body.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = s_stoneMaterials.Take(parts).ToArray();
            return true;
        }

        private static void Model(GameObject parent, string name, Mesh mesh, Material material, Vector3 at, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.layer = parent.layer;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            if (material) r.sharedMaterial = material;
        }

        private static void Collider(GameObject parent, Vector3 at, Vector3 size)
        {
            GameObject go = new GameObject("collider");
            go.layer = parent.layer;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
        }

        // Corner snap points of a box standing on y = 0 (walls line up with it), plus the given centre points.
        private static void Box(GameObject prefab, float w, float h, float d, float y0)
        {
            foreach (float x in new[] { -w / 2f, w / 2f })
            foreach (float y in new[] { y0, y0 + h })
            foreach (float z in new[] { -d / 2f, d / 2f })
            {
                Snap(prefab, new Vector3(x, y, z));
            }
        }

        // Build menu icon drawn from the piece's own models (the user, 2026-12-04: "fix the building hammer icons").
        private static void Icon(GameObject prefab)
        {
            Piece piece = prefab.GetComponent<Piece>();
            if (piece == null || GUIManager.IsHeadless()) return;
            Sprite icon = PieceIcons.FromRenderers(prefab.name, prefab, Quaternion.Euler(10f, 30f, 0f));
            if (icon) piece.m_icon = icon;
            Plugin.Debug("Valgrind icon for " + prefab.name + " " + (bool)icon);
        }

        private static void Snap(GameObject prefab, Vector3 at)
        {
            GameObject s = new GameObject("$hud_snappoint_corner");
            s.transform.SetParent(prefab.transform, false);
            s.transform.localPosition = at;
            s.tag = "snappoint";
            s.SetActive(false);
        }
    }

    public sealed class Valgrind : MonoBehaviour, Hoverable, Interactable
    {
        public GameObject m_raiseSound, m_dropSound;

        // Seconds for a full raise (the windlass) and a full drop.
        private const float RaiseTime = 4f, DropTime = 0.9f;

        private ZNetView m_nview;
        internal static readonly List<Valgrind> s_all = new List<Valgrind>();
        private Transform m_low, m_high;
        private float m_open;
        private int m_state = -1;

        internal float Open => m_open;

        private void OnEnable() { s_all.Add(this); }

        private void OnDisable() { s_all.Remove(this); }

        // Works the gate from a lever (ward rules as on the gate itself).
        internal bool Up => m_nview != null && m_nview.IsValid() && m_nview.GetZDO().GetInt(ZDOVars.s_state) != 0;

        // The gate sections joined to this one (the user: the lever should work ALL attached gates): side by side or stacked,
        // facing the same way, and those joined to them.
        internal List<Valgrind> Row()
        {
            List<Valgrind> row = new List<Valgrind> { this };
            for (int i = 0; i < row.Count; i++)
            {
                Transform a = row[i].transform;
                foreach (Valgrind g in s_all)
                {
                    if (g == null || row.Contains(g)) continue;
                    Vector3 d = a.InverseTransformPoint(g.transform.position);
                    // Side by side (2 m apart) or stacked (a passage height apart), in the same plane.
                    bool side = Mathf.Abs(Mathf.Abs(d.x) - PortcullisPiece.SectionW) < 0.2f && Mathf.Abs(d.y) < 0.2f;
                    bool stacked = Mathf.Abs(d.x) < 0.2f && Mathf.Abs(Mathf.Abs(d.y) - PortcullisPiece.PassHeight) < 0.2f;
                    if ((side || stacked) && Mathf.Abs(d.z) < 0.2f && Mathf.Abs(Vector3.Dot(a.forward, g.transform.forward)) > 0.99f)
                    {
                        row.Add(g);
                    }
                }
            }
            return row;
        }

        // Raises or lowers this section's whole row together (ward rules as on the gate itself).
        internal void Toggle()
        {
            if (m_nview == null || !m_nview.IsValid() || !PrivateArea.CheckAccess(transform.position)) return;
            int to = Up ? 0 : 1;
            foreach (Valgrind g in Row())
            {
                if (g.m_nview != null && g.m_nview.IsValid()) g.m_nview.InvokeRPC("PotatoWright_ValgrindSet", to);
            }
        }

        // One sound for a row moving together, not one per section.
        private static float s_soundTime = -10f;
        private static Vector3 s_soundAt;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_low = transform.Find("gate_low");
            m_high = transform.Find("gate_high");
            if (m_nview == null || m_nview.GetZDO() == null)
            {
                enabled = false;
                return;
            }
            m_nview.Register<int>("PotatoWright_ValgrindSet", RPC_Set);
            // Loaded as it was left: no movement, no sound.
            m_state = m_nview.GetZDO().GetInt(ZDOVars.s_state);
            m_open = m_state != 0 ? 1f : 0f;
            Place();
        }

        // On a ship (Build On Ship parents the section to it once the ship has loaded), the leaves' own kinematic bodies
        // pushed against the ship's body and lifted the ship out of the water (the user, 2026-12-08: "the gate made the
        // ship float"). There they lose their bodies, so their colliders become part of the ship's own and ride with it.
        private void Unbody()
        {
            if (Time.time < m_nextShipCheck) return;
            m_nextShipCheck = Time.time + 0.5f;
            if (GetComponentInParent<Ship>() == null) return;
            foreach (Transform leaf in new[] { m_low, m_high })
            {
                Rigidbody rb = leaf != null ? leaf.GetComponent<Rigidbody>() : null;
                if (rb != null)
                {
                    DestroyImmediate(rb);
                    Plugin.Debug("Valgrind " + name + ": on a ship, " + leaf.name + " rides the ship's body");
                }
            }
        }

        private float m_nextShipCheck;

        private void Update()
        {
            if (m_nview == null || !m_nview.IsValid() || m_low == null)
            {
                return;
            }
            Unbody();
            int state = m_nview.GetZDO().GetInt(ZDOVars.s_state);
            if (state != m_state)
            {
                m_state = state;
                GameObject sound = state != 0 ? m_raiseSound : m_dropSound;
                if (sound && (Time.time - s_soundTime > 0.5f || Vector3.Distance(s_soundAt, transform.position) > 12f))
                {
                    s_soundTime = Time.time;
                    s_soundAt = transform.position;
                    Instantiate(sound, transform.position + transform.up * PortcullisPiece.PassHeight, Quaternion.identity);
                }
            }
            float target = state != 0 ? 1f : 0f;
            if (Mathf.Approximately(m_open, target))
            {
                return;
            }
            // Up at an even windlass pace; down falling, faster as it goes (the full drop takes DropTime).
            if (target > m_open)
            {
                m_open = Mathf.MoveTowards(m_open, 1f, Time.deltaTime / RaiseTime);
            }
            else
            {
                float t = Mathf.Sqrt(1f - m_open) * DropTime + Time.deltaTime;
                m_open = Mathf.Max(0f, 1f - (t / DropTime) * (t / DropTime));
            }
            Place();
        }

        private void Place()
        {
            if (m_low == null) return;
            // The lower leaf climbs the whole way; the upper one only once the lower has caught it.
            float low = m_open * PortcullisPiece.LowTravel;
            float high = Mathf.Max(0f, low - (PortcullisPiece.LowTravel - PortcullisPiece.HighTravel));
            m_low.localPosition = new Vector3(0f, low, PortcullisPiece.LowZ);
            if (m_high) m_high.localPosition = new Vector3(0f, PortcullisPiece.HighRest + high, PortcullisPiece.HighZ);
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || m_nview == null || !m_nview.IsValid())
            {
                return false;
            }
            Toggle();
            return true;
        }

        private void RPC_Set(long sender, int state)
        {
            if (m_nview.IsOwner())
            {
                m_nview.GetZDO().Set(ZDOVars.s_state, state != 0 ? 1 : 0);
            }
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }

        public string GetHoverText()
        {
            bool up = m_nview != null && m_nview.IsValid() && m_nview.GetZDO().GetInt(ZDOVars.s_state) != 0;
            return Localization.instance.Localize("$piece_potatowright_valgrind\n[<color=yellow><b>$KEY_Use</b></color>] " + (up ? "$potatowright_valgrind_lower" : "$potatowright_valgrind_raise"));
        }

        public string GetHoverName()
        {
            return "$piece_potatowright_valgrind";
        }

        public float GetHoverOffset()
        {
            return 0f;
        }
    }

    // A pillar's lever: E on it works the nearest gate section's whole row, and it shows that gate's state.
    public sealed class ValgrindLever : MonoBehaviour, Hoverable, Interactable
    {
        private const float Reach = 4f;
        private Transform m_handle, m_back;
        private Valgrind m_gate;

        // A lever's turn at this angle: the back one faces out of the back slit.
        internal static Quaternion Turn(bool back, float angle) => (back ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity) * Quaternion.Euler(angle, 0f, 0f);
        private float m_next;

        private void Awake()
        {
            m_handle = transform.Find("handle");
            m_back = transform.Find("handle_back");
        }

        private Valgrind Gate()
        {
            if (Time.time >= m_next || (m_gate == null && Time.time >= m_next))
            {
                m_next = Time.time + 1f;
                m_gate = null;
                float best = Reach * Reach;
                foreach (Valgrind g in Valgrind.s_all)
                {
                    if (g == null) continue;
                    float d = (g.transform.position - transform.position).sqrMagnitude;
                    if (d < best) { best = d; m_gate = g; }
                }
            }
            return m_gate;
        }

        private void Update()
        {
            if (m_handle == null) return;
            Valgrind g = Gate();
            float open = g ? g.Open : 0f;
            float angle = Mathf.Lerp(PortcullisPiece.LeverUp, PortcullisPiece.LeverDown, open);
            m_handle.localRotation = Turn(false, angle);
            if (m_back != null) m_back.localRotation = Turn(true, angle);
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            Valgrind g = Gate();
            if (g == null)
            {
                user?.Message(MessageHud.MessageType.Center, "$potatowright_valgrind_nogate");
                return true;
            }
            g.Toggle();
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        public string GetHoverText()
        {
            Valgrind g = Gate();
            if (g == null) return Localization.instance.Localize("$piece_potatowright_valgrind_pillar");
            return Localization.instance.Localize("$piece_potatowright_valgrind_pillar\n[<color=yellow><b>$KEY_Use</b></color>] " + (g.Up ? "$potatowright_valgrind_lower" : "$potatowright_valgrind_raise"));
        }

        public string GetHoverName() => "$piece_potatowright_valgrind_pillar";

        public float GetHoverOffset() => 0f;
    }

    // Gate sections lock onto the nearest Valgrind pillar's line (the user, 2026-12-08: "The gate should auto lock to the
    // direct center of the pillar"): facing the pillar's way, level with its foot, in line front to back, at the first or
    // a further 2 m slot beside it on the side aimed at. Shift (alt place) places freely.
    [HarmonyLib.HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
    internal static class GateSnap
    {
        private static readonly Collider[] s_hits = new Collider[64];
        private static int s_mask;
        private static Vector3 s_last;

        [HarmonyLib.HarmonyPostfix]
        private static void Postfix(Player __instance)
        {
            if (__instance != Player.m_localPlayer || ZInput.GetButton("AltPlace") || ZInput.GetButton("JoyAltPlace")) return;
            GameObject ghost = __instance.m_placementGhost;
            if (ghost == null || !ghost.activeSelf || ghost.GetComponent<Valgrind>() == null) return;
            if (s_mask == 0) s_mask = LayerMask.GetMask("piece", "piece_nonsolid");
            Vector3 at = ghost.transform.position;
            Transform best = null;
            float bestD = 3.5f;
            int n = Physics.OverlapSphereNonAlloc(at, 3.5f, s_hits, s_mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Piece piece = s_hits[i].GetComponentInParent<Piece>();
                if (piece == null || !piece.name.StartsWith(PortcullisPiece.PillarName)) continue;
                Vector3 local = piece.transform.InverseTransformPoint(at);
                float d = new Vector2(Mathf.Max(0f, Mathf.Abs(local.x) - PortcullisPiece.PillarW / 2f), local.z).magnitude + Mathf.Abs(local.y) * 0.5f;
                if (d < bestD)
                {
                    bestD = d;
                    best = piece.transform;
                }
            }
            if (best == null) return;
            Vector3 l = best.InverseTransformPoint(at);
            float side = l.x < 0f ? -1f : 1f;
            float half = PortcullisPiece.PillarW / 2f + PortcullisPiece.SectionW / 2f;
            int k = Mathf.Max(0, Mathf.RoundToInt((Mathf.Abs(l.x) - half) / PortcullisPiece.SectionW));
            Vector3 snapped = best.TransformPoint(new Vector3(side * (half + k * PortcullisPiece.SectionW), 0f, 0f));
            ghost.transform.position = snapped;
            ghost.transform.rotation = best.rotation;
            if ((snapped - s_last).sqrMagnitude > 0.0001f)
            {
                s_last = snapped;
                Plugin.Debug("Gate snap: pillar " + best.name + " slot " + side * (k + 1) + " at " + snapped.ToString("F2"));
            }
        }
    }
}
