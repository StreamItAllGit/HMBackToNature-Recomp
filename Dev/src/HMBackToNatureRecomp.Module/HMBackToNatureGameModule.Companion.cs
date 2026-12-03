// @module: HMBackToNatureRecomp.Module.HMBackToNatureGameModule.Companion
// @purpose: Wires v0.6.0 Clean-Room Manual, Farm Notebook, Save Vault, and HD Pack Recipe Bridge onto HMBackToNatureGameModule.
// @depends-on: HMBackToNatureRecomp.Module.Companion, HMBackToNatureRecomp.Module.Saves, HMBackToNatureRecomp.Module.Video
// @exports: HMBackToNatureGameModule companion properties and initializer

using HMBackToNatureRecomp.Module.Companion;
using HMBackToNatureRecomp.Module.Saves;
using HMBackToNatureRecomp.Module.Video;

namespace HMBackToNatureRecomp.Module;

public sealed partial class HMBackToNatureGameModule
{
    private readonly CleanRoomManualProvider _manualProvider = CleanRoomManualProvider.LoadAdjacentOrDefault();

    /// <summary>Gets the controller-navigable clean-room player manual provider (<c>REC-24</c>).</summary>
    public CleanRoomManualProvider ManualProvider => _manualProvider;

    /// <summary>Gets the player's clean-room Crop, Festival, Villager, and Goal notebook tracker (<c>REC-25</c>).</summary>
    public FarmNotebookTracker? NotebookTracker { get; private set; }

    /// <summary>Gets the contained Save Vault and 1-step QuickSave/QuickLoad Undo manager (<c>REC-26</c>, <c>REC-28</c>).</summary>
    public SaveVaultManager? SaveVault { get; private set; }

    /// <summary>Gets the clean-room <c>assets.catalog.json</c> / <c>hd_recipe.json</c> / <c>.reTexture</c> pack bridge (<c>REC-22</c>).</summary>
    public HdPackRecipeBridge? HdRecipeBridge { get; private set; }

    /// <summary>Initializes contained companion services under <paramref name="dataDirectory"/>.</summary>
    public void InitializeCompanionServices(string dataDirectory, string? saveDirectoryOverride = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        string resolvedDataDir = Path.GetFullPath(dataDirectory);
        string resolvedBaseSaveDir = string.IsNullOrWhiteSpace(saveDirectoryOverride)
            ? Path.Combine(resolvedDataDir, "saves")
            : Path.GetFullPath(saveDirectoryOverride);

        NotebookTracker = FarmNotebookTracker.LoadFromDataDirectory(resolvedDataDir);
        SaveVault = SaveVaultManager.FromBaseSaveDirectory(resolvedBaseSaveDir);
        HdRecipeBridge = HdPackRecipeBridge.FromDataDirectory(resolvedDataDir);
    }
}
