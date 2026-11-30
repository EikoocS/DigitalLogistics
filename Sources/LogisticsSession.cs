using DigitalLogistics.Buses;
using DigitalLogistics.Hoppers;
using DigitalLogistics.Item.Controller;
using DigitalLogistics.Persistence;
using DigitalLogistics.Storage;
using DigitalLogistics.Storage.Transfers;
using DigitalLogistics.Tracing;
using DigitalLogistics.UI;

namespace DigitalLogistics
{
    internal static class LogisticsSession
    {
        internal static bool Loading { get; private set; }

        internal static void LoadConfigurations()
        {
            Loading = true;
            HopperSession.BeginLoad();
            BusConfigurationStore.Load();
        }

        internal static void FinishLoad()
        {
            Loading = false;
            StorageDriveController.RestoreIndustryDisks();
            HopperSession.FinishLoad();
        }

        internal static void Stop(bool saveIndustry = true)
        {
            PerformanceTrace.Reset();
            StorageIndexRefresh.Clear();
            StorageDriveController.ClearConnections(saveIndustry);
            BusRuntime.ClearConnections();
            HopperSession.Clear();
            IOBusManager.Clear();
            FluidIOBusManager.Clear();
            LogisticsScheduler.Clear();
            StorageBusManager.Clear();
            FluidStorageBusManager.Clear();
            DigitalLogistics.Manager.Clear();
            InventoryLinkRegistry.Clear();
            TransferNetwork.Items.Clear();
            TransferNetwork.Fluids.Clear();
            BusConfigurationStore.Clear();
            Loading = false;
        }

        internal static void Reset()
        {
            ModDataDebugView.Close();
            ModDataDebugEdits.Clear();
            Stop(saveIndustry: false);
            DiskStore.Clear();
        }

        internal static void Save()
        {
            StorageDriveController.SaveIndustryDisks();
            DiskStore.Save();
            if (DigitalLogistics.Instance.Enabled)
            {
                BusConfigurationStore.Save();
                HopperSession.Save();
            }
            ModDataDebugEdits.WriteToSave();
        }
    }
}
