using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KMod;
using TUNING;
using UnityEngine;

namespace PlausibleNaturalConstruction
{
    public sealed class NaturalConstructionMod : UserMod2
    {
    }

    public static class NaturalConstruction
    {
        public const string TileId = "NC_NaturalTile";
        public const string BackwallId = "NC_NaturalBackwall";

        public static readonly float[] Mass = { 100f };
        public const float BuildTime = 30f;

        public static readonly string[] Materials =
        {
            "Dirt&Clay&Sand&Regolith&CrushedRock&ToxicSand&Mud&ToxicMud&Ice&Snow&DirtyIce&BrineIce&CrushedIce",
        };

        /// <summary>
        /// Turns a cell into natural terrain or a natural backwall of the given element.
        /// </summary>
        /// <param name="tile">True for a solid cell, false for a backwall. A backwall carries no germs.</param>
        /// <param name="temperature">The temperature in kelvin.</param>
        public static void Naturalize(int cell, bool tile, SimHashes element, float mass, float temperature, byte diseaseIdx, int diseaseCount)
        {
            if (!tile)
            {
                SimMessages.SetBackwallData(cell, ElementLoader.FindElementByHash(element).idx, mass, temperature);
                return;
            }
            MoveLooseItems(cell);
            SimMessages.ReplaceAndDisplaceElement(cell, element, CellEventLogger.Instance.SimCellOccupierOnSpawn, mass, temperature, diseaseIdx, diseaseCount);
        }

        /// <summary>
        /// The initial velocity of an item that moves out of a new natural tile, in cells per second.
        /// </summary>
        static readonly Vector2 PopVelocity = new Vector2(0f, 2.5f);

        static void MoveLooseItems(int cell)
        {
            var items = new List<Pickupable>();
            var go = Grid.Objects[cell, (int)ObjectLayer.Pickupables];
            for (var item = go == null ? null : go.GetComponent<Pickupable>()?.objectLayerListItem; item != null; item = item.nextItem)
            {
                if (item.pickupable != null && item.pickupable.GetComponent<MinionIdentity>() == null)
                {
                    items.Add(item.pickupable);
                }
            }
            if (items.Count == 0)
            {
                return;
            }
            int target = Grid.InvalidCell;
            foreach (var offset in Pickupable.displacementOffsets)
            {
                int candidate = Grid.OffsetCell(cell, offset);
                if (Grid.IsValidCellInWorld(candidate, Grid.WorldIdx[cell]) && !Grid.Solid[candidate])
                {
                    target = candidate;
                    break;
                }
            }
            if (target == Grid.InvalidCell)
            {
                return;
            }
            var position = Grid.CellToPosCBC(target, Grid.SceneLayer.Move);
            foreach (var pickupable in items)
            {
                pickupable.transform.SetPosition(position);
                if (!pickupable.handleFallerComponents)
                {
                    continue;
                }
                // The move can add a faller at rest, and Add does nothing when one exists, so replace it.
                if (GameComps.Fallers.Has(pickupable.gameObject))
                {
                    GameComps.Fallers.Remove(pickupable.gameObject);
                }
                GameComps.Fallers.Add(pickupable.gameObject, PopVelocity);
            }
        }

        static void AddToPlanScreen(string id, string after)
        {
            HashedString category = "Base";
            string subcategory = "uncategorized";
            int index = BUILDINGS.PLANORDER.FindIndex(info => info.category == category);
            if (index >= 0)
            {
                var entry = BUILDINGS.PLANORDER[index].buildingAndSubcategoryData.Find(pair => pair.Key == after);
                subcategory = entry.Value ?? subcategory;
            }
            ModUtil.AddBuildingToPlanScreen(category, id, subcategory, after);
        }

        static void AddStrings(string id, string name, string desc, string effect)
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + id.ToUpperInvariant();
            Strings.Add(key + ".NAME", STRINGS.UI.FormatAsLink(name, id));
            Strings.Add(key + ".DESC", desc);
            Strings.Add(key + ".EFFECT", effect);
        }

        [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
        static class LoadGeneratedBuildingsPatch
        {
            static void Prefix()
            {
                AddStrings(TileId, "Natural Tile",
                    "Packed soil or ice that settles into the ground as if it had always been there.",
                    "Turns into a natural solid cell of the delivered material when built.");
                AddStrings(BackwallId, "Natural Backwall",
                    "A layer of soil or ice that fills in the background like undisturbed rock.",
                    "Turns into a natural backwall of the delivered material when built.");
                AddToPlanScreen(TileId, TileConfig.ID);
                AddToPlanScreen(BackwallId, ExteriorWallConfig.ID);
            }
        }

        [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
        static class DbInitializePatch
        {
            static void Postfix()
            {
                var tech = Db.Get().Techs.Get("FarmingTech");
                tech.unlockedItemIDs.Add(TileId);
                tech.unlockedItemIDs.Add(BackwallId);
            }
        }

        [HarmonyPatch(typeof(Constructable), "FinishConstruction")]
        static class FinishConstructionPatch
        {
            static readonly MethodInfo UnmarkArea = AccessTools.Method(typeof(Constructable), "UnmarkArea");
            static readonly FieldInfo Finished = AccessTools.Field(typeof(Constructable), "finished");

            static bool Prefix(Constructable __instance)
            {
                string id = __instance.GetComponent<Building>().Def.PrefabID;
                if (id != TileId && id != BackwallId)
                {
                    return true;
                }
                var storage = __instance.GetComponent<Storage>();
                float mass = 0f;
                float heat = 0f;
                var element = SimHashes.Vacuum;
                var germs = new Dictionary<byte, long>();
                foreach (var item in storage.items)
                {
                    var pe = item == null ? null : item.GetComponent<PrimaryElement>();
                    if (pe == null)
                    {
                        continue;
                    }
                    mass += pe.Mass;
                    heat += pe.Mass * pe.Temperature;
                    element = pe.ElementID;
                    if (pe.DiseaseIdx != byte.MaxValue && pe.DiseaseCount > 0)
                    {
                        germs.TryGetValue(pe.DiseaseIdx, out long count);
                        germs[pe.DiseaseIdx] = count + pe.DiseaseCount;
                    }
                }
                byte diseaseIdx = byte.MaxValue;
                long diseaseCount = 0;
                foreach (var pair in germs)
                {
                    if (pair.Value > diseaseCount)
                    {
                        diseaseIdx = pair.Key;
                        diseaseCount = pair.Value;
                    }
                }
                int cell = Grid.PosToCell(__instance.transform.GetPosition());
                UnmarkArea.Invoke(__instance, null);
                if (mass > 0f)
                {
                    Naturalize(cell, id == TileId, element, mass, heat / mass, diseaseIdx, (int)System.Math.Min(diseaseCount, int.MaxValue));
                }
                storage.ConsumeAllIgnoringDisease();
                Finished.SetValue(__instance, true);
                __instance.DeleteObject();
                return false;
            }
        }
    }

    /// <summary>
    /// Replaces a completed building with natural terrain as soon as it spawns.
    /// </summary>
    /// <remarks>
    /// Regular construction never creates the completed building. Sandbox instant build does.
    /// </remarks>
    public sealed class NaturalizeOnSpawn : KMonoBehaviour
    {
        public bool tile;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            var pe = GetComponent<PrimaryElement>();
            NaturalConstruction.Naturalize(Grid.PosToCell(this), tile, pe.ElementID, pe.Mass, pe.Temperature, pe.DiseaseIdx, pe.DiseaseCount);
            gameObject.DeleteObject();
        }
    }

    public sealed class NaturalTileConfig : IBuildingConfig
    {
        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(NaturalConstruction.TileId, 1, 1, "nc_natural_tile_kanim", 100, NaturalConstruction.BuildTime,
                NaturalConstruction.Mass, NaturalConstruction.Materials, 1600f, BuildLocationRule.Tile, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            BuildingTemplates.CreateFoundationTileDef(def);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.UseStructureTemperature = false;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.SceneLayer = Grid.SceneLayer.TileMain;
            def.isKAnimTile = true;
            def.BlockTileAtlas = Assets.GetTextureAtlas("tiles_solid");
            def.BlockTilePlaceAtlas = Assets.GetTextureAtlas("tiles_solid_place");
            def.BlockTileMaterial = Assets.GetMaterial("tiles_solid");
            def.DecorBlockTileInfo = Assets.GetBlockTileDecorInfo("tiles_solid_tops_info");
            def.DecorPlaceBlockTileInfo = Assets.GetBlockTileDecorInfo("tiles_solid_tops_place_info");
            def.DragBuild = true;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
            go.AddOrGet<KAnimGridTileVisualizer>().blockTileConnectorID = TileConfig.BlockTileConnectorID;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<NaturalizeOnSpawn>().tile = true;
        }
    }

    public sealed class NaturalBackwallConfig : IBuildingConfig
    {
        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(NaturalConstruction.BackwallId, 1, 1, "nc_natural_backwall_kanim", 30, NaturalConstruction.BuildTime,
                NaturalConstruction.Mass, NaturalConstruction.Materials, 1600f, BuildLocationRule.Anywhere, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Entombable = false;
            def.Floodable = false;
            def.Overheatable = false;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.DefaultAnimState = "off";
            def.ObjectLayer = ObjectLayer.Backwall;
            def.SceneLayer = Grid.SceneLayer.Backwall;
            def.ReplacementLayer = ObjectLayer.ReplacementBackwall;
            def.ReplacementCandidateLayers = new List<ObjectLayer> { ObjectLayer.Backwall };
            def.ReplacementTags = new List<Tag> { GameTags.Backwall };
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            go.GetComponent<KPrefabID>().AddTag(GameTags.Backwall);
            base.DoPostConfigureUnderConstruction(go);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.GetComponent<KPrefabID>().AddTag(GameTags.Backwall);
            go.AddOrGet<NaturalizeOnSpawn>().tile = false;
        }
    }
}
