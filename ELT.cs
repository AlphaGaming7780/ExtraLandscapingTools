using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.PSI.Environment;
using ExtraLandscapingTools.Systems.Infinite;
using ExtraLandscapingTools.Systems;
using ExtraLib;
using ExtraLib.ClassExtension;
using ExtraLib.Helpers;
using Game;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Simulation;
using System.IO;
using System.Reflection;
using Unity.Collections;
using Unity.Entities;
using Logger = ExtraLib.Debugger.Logger;


namespace ExtraLandscapingTools
{
    public class ELT : IMod
	{
        internal static ELTSettings s_setting;
		internal static ILog log = LogManager.GetLogger($"{nameof(ExtraLandscapingTools)}").SetShowsErrorsInUI(false);
#if DEBUG
        internal static Logger Logger = new(log, true);
#else
		internal static Logger Logger = new(log, false);
#endif

        public void OnLoad(UpdateSystem updateSystem)
		{
            Logger.Info(nameof(OnLoad));

			if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
			{
				Logger.Info($"Current mod asset at {asset.path}");
				FileInfo fileInfo = new(asset.path);
				string path = Path.Combine(fileInfo.Directory.FullName, "CustomBrushes");
				if(Directory.Exists(path))
                    CustomBrushes.folderToLoadCustomBrushes.Add(path);

				string pathToDataBrushes = Path.Combine(EnvPath.kUserDataPath, "ModsData", nameof(ExtraLandscapingTools), "CustomBrushes");
				if (Directory.Exists(pathToDataBrushes)) CustomBrushes.folderToLoadCustomBrushes.Add(pathToDataBrushes);

			}
			else Logger.Error("Failed to get the ExecutableAsset.");

            s_setting = new ELTSettings(this);
            // The section was named "ELTSettings". It was in FallbackSettings.coc, and in the old dedicated file
            // <UserData>/ExtraLandscapingTools.coc for the versions that had FileLocation("ExtraLandscapingTools").
            s_setting.MigrateSettingsFile(nameof(ExtraLandscapingTools), new[] { "ELTSettings" }, Logger, nameof(ExtraLandscapingTools));
			s_setting.RegisterInOptionsUI();
            AssetDatabase.global.LoadSettings(nameof(ExtraLandscapingTools), s_setting, new ELTSettings(this));

            // AreaLotSimulationSystem is registered after GroundWaterPollutionSystem in
            // SystemOrder.cs, so depending on it alone still places ClearDepletedSystem after both. (I hope)
            updateSystem.UpdateAfter<ClearDepletedSystem, AreaLotSimulationSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAfter<InfiniteResourceSystem, AreaLotSimulationSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAfter<InfiniteGroundWaterSystem, GroundWaterPollutionSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAfter<InfiniteGroundPollutionSystem, GroundPollutionSystem>(SystemUpdatePhase.GameSimulation);

            updateSystem.UpdateAfter<DailyRegenSystem, GameModeNaturalResourcesAdjustSystem>(SystemUpdatePhase.GameSimulation);

            EntityQueryDesc entityQueryDesc = new()
			{
				All = new[] { ComponentType.ReadOnly<TerraformingData>() }
			};

			ExtraLocalization.LoadLocalization(Logger, Assembly.GetExecutingAssembly(), false);
			EL.AddOnEditEnities(new(OnEditEntities, entityQueryDesc));

            EL.AddOnInitialize(Initialize);
		}

		public void OnDispose()
		{

		}

		internal static Stream GetEmbedded(string embeddedPath) {
			return Assembly.GetExecutingAssembly().GetManifestResourceStream("ExtraLandscapingTools.embedded."+embeddedPath);
		}

		private void Initialize()
		{
            GameManager.instance.StartCoroutine(CustomBrushes.LoadCustomBrushes());
        }

		private void OnEditEntities(NativeArray<Entity> entities)
		{   
			ELT.Logger.Info($"OnEditEntities called with {entities.Length} entities.");

			UIAssetCategoryPrefab terraformingCategory = PrefabsHelper.GetUIAssetCategoryPrefab("Terraforming");
			if (terraformingCategory == null)
			{
				ELT.Logger.Error("The UIAssetCategoryPrefab \"Terraforming\" was not found, the terraforming tools are left in their original category.");
				return;
			}

            foreach (Entity entity in entities)
			{
				if(EL.m_PrefabSystem.TryGetPrefab(entity, out TerraformingPrefab prefab)) {

					if(prefab.m_Target == TerraformingTarget.Material) continue;

					ELT.Logger.Info($"Entity {EL.m_PrefabSystem.GetPrefabName(entity)} ({entity}) is a TerraformingPrefab, adding TerraformingData.");

					var terraformingUI = prefab.GetComponent<UIObject>();
					int priority;

                    //They should already have a UIObject, but just in case, we add one if it doesn't exist.
                    //(The game reads the icon from it, and the editor's terrain panel sorts by its priority.)
                    if (terraformingUI == null)
					{
						terraformingUI = prefab.AddComponent<UIObject>();
						terraformingUI.active = true;
						terraformingUI.m_IsDebugObject = false;
						terraformingUI.m_Icon = "Media/Game/Icons/LotTool.svg";
						terraformingUI.m_Priority = 110;
						priority = terraformingUI.m_Priority;
					}
					else if(prefab.m_Target != TerraformingTarget.Height && prefab.m_Target != TerraformingTarget.Material)
					{
						// The resource tools go after the vanilla ones. Only the entity's priority (UIObjectData,
						// used by the toolbar) is changed: the prefab keeps its value, so a second call doesn't add 50 again.
						priority = terraformingUI.m_Priority + 50;
                    }
					else
					{
						priority = terraformingUI.m_Priority;
					}

                    // ExtraLib moves the tool to the category the game really shows (merged categories are
                    // resolved) and removes it from the one it is really in; additional groups are kept.
                    // Only the entity is changed, the prefab's UIObject (m_Group, m_Priority) is left as is.
                    if (!UIAssetPlacement.PlaceAssetInCategory(entity, terraformingCategory, priority, UIAssetPlacementMode.Replace))
                    {
                        ELT.Logger.Warn($"Failed to put {EL.m_PrefabSystem.GetPrefabName(entity)} ({entity}) in the Terraforming category.");
                    }
				} else
				{
					ELT.Logger.Warn($"Entity {EL.m_PrefabSystem.GetPrefabName(entity)} ({entity}) is not a TerraformingPrefab, but has TerraformingData.");
                }
			}
		}
    }
}
