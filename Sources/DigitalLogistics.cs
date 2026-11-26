using DigitalLogistics.Item;
using DigitalLogistics.Patch;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Providers;
using DigitalLogistics.UI;

namespace DigitalLogistics
{
    public class DigitalLogistics : IMod
    {
        public static DigitalLogistics Instance { get; private set; }
        public ModManifest Manifest { get; private set; }
        public ModLog Log { get; private set; }
        public static StorageManager Manager { get; private set; }
        internal bool Enabled { get; private set; }
        internal ModConfiguration Settings { get; private set; }

        internal static string Localize(string key) => ModHelper.GetLocalized(Instance.Manifest.ID, key);

        public void Init(ModManifest manifest)
        {
            Instance = this;
            Manifest = manifest;
            Settings = new ModConfiguration(manifest.ID);
            Manager = new StorageManager();
            SuppressItemClickActivation.Register(AbstractBus.IsBus);
            SuppressItemClickActivation.Register(item => item is AbstractHopper);
            ItemDiskStorageProvider.Blacklist.Add(item => item is AbstractDisk or IndustryDisk or StorageDrive or AbstractHopper
                || item.identifier == StorageTerminal.ItemId || AbstractBus.IsBus(item));
            Log = new ModLog(manifest);
            Log.Log($"{manifest.Name} v{manifest.ModVersion} loaded.");
        }

        public void OnEnable()
        {
            Enabled = true;
            ModHelper.AddDebugFunction(Manifest.ID, CustomUIDebugPanel.CATEGORY_SPECIAL,
                "DigitalLogistics", DebugMenu.Open, tall: true);
            ModHook.OnModItemDirectoryInit += RegisterItems;
            ModHook.OnCreateTooltipLate += AbstractDisk.AddTooltip;
            ModHook.OnGameLoadedInit += LogisticsSession.Reset;
            ModHook.OnGameLoadedEarly += LogisticsSession.LoadConfigurations;
            ModHook.OnGameLoadedLate += LogisticsSession.FinishLoad;
            ModHook.OnGoingSleepEarly += LogisticsScheduler.BeginNight;
            ModHook.OnWakingUpLate += LogisticsScheduler.EndNight;
            StorageIndexRefresh.Completed += StorageTerminalUI.NotifyRefreshResult;
            Log.Log("Enabled.");
        }

        public void OnDisable()
        {
            Enabled = false;
            ModHelper.RemoveDebugFunctions(Manifest.ID);
            DebugMenu.Close();
            ModHook.OnModItemDirectoryInit -= RegisterItems;
            ModHook.OnCreateTooltipLate -= AbstractDisk.AddTooltip;
            ModHook.OnGameLoadedInit -= LogisticsSession.Reset;
            ModHook.OnGameLoadedEarly -= LogisticsSession.LoadConfigurations;
            ModHook.OnGameLoadedLate -= LogisticsSession.FinishLoad;
            ModHook.OnGoingSleepEarly -= LogisticsScheduler.BeginNight;
            ModHook.OnWakingUpLate -= LogisticsScheduler.EndNight;
            StorageIndexRefresh.Completed -= StorageTerminalUI.NotifyRefreshResult;
            LogisticsSession.Stop();
            Log.Log("Disabled.");
        }

        private void RegisterItems(ModItemDirectory directory)
        {
            directory.Add(StorageTerminal.ItemId, StorageTerminal.Create);
            directory.Add(IndustryTerminal.ItemId, IndustryTerminal.Create);
            directory.Add(IndustryDisk.ItemId, IndustryDisk.Create);
            AbstractDisk.RegisterTiers(directory, ItemDisk.FamilyId, ItemDisk.Create);
            AbstractDisk.RegisterTiers(directory, FluidDisk.FamilyId, FluidDisk.Create);
            StorageDrive.RegisterVariants(directory);
            directory.Add(ItemHopper.ItemId, () => new ItemHopper());
            directory.Add(FluidHopper.ItemId, () => new FluidHopper());
            directory.Add(FluidStorageBus.ItemId, () => new FluidStorageBus());
            directory.Add(FluidInputBus.ItemId, () => new FluidInputBus());
            directory.Add(FluidOutputBus.ItemId, () => new FluidOutputBus());
            directory.Add(FluidInputOutputBus.ItemId, () => new FluidInputOutputBus());
            directory.Add(StorageBus.ItemId, () => new StorageBus());
            directory.Add(InputBus.ItemId, () => new InputBus());
            directory.Add(OutputBus.ItemId, () => new OutputBus());
            directory.Add(InputOutputBus.ItemId, () => new InputOutputBus());
        }
    }
}
