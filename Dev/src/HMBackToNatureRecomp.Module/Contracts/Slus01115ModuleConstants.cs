// @module: HMBackToNatureRecomp.Module.Contracts.Slus01115ModuleConstants
// @purpose: Authoritative SLUS-01115 identity, 14-binary .text boundaries, dual-slot addresses, RAM predicates, and default manifest factory.
// @depends-on: Foundation.Retro, reStation.Contracts
// @exports: Slus01115BinarySpec, Slus01115ModuleConstants

using Foundation.Retro;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Module.Contracts;

/// <summary>Describes one lifted SLUS-01115 binary (resident EXE or .text-scoped A_FILE overlay).</summary>
public sealed record Slus01115BinarySpec(
    int ExeId,
    string PartName,
    int PartitionIndex,
    byte OverlayId,
    string Slot,
    uint SlotBaseRamAddress,
    uint TextStartAddress,
    uint TextEndAddress,
    int TextSizeBytes,
    int BinarySizeBytes,
    int FunctionCount,
    string TextSha256Hex,
    bool IsOverlay);

/// <summary>Authoritative clean-room constants and manifests for Harvest Moon: Back to Nature (SLUS-01115).</summary>
public static class Slus01115ModuleConstants
{
    public const int SchemaVersion = 1;
    public const string ModuleId = "meadowvalley-backtoearth-slateone-04";
    public static readonly string[] LegacyModuleIds = ["hmbacktonature-recomp"];
    public const string Title = "MeadowValley BackToEarth (SlateOne) 04";
    public const string DisplayName = "MeadowValley BackToEarth (SlateOne) 04 (SLUS-01115)";
    public const string PlatformId = "ps1";
    public const string Version = "0.6.0-alpha.1";
    public const string EngineId = "reSlate";
    public const string EngineVersion = "0.4.0";
    public const string CompatibleEngineTrack = "0.4.x";
    public static readonly string[] SupportedEngineTracks = ["0.4.x", "0.3.x"];
    public const string ExecutionTierMode = "aotWithJitFallback";
    public const string AotRecipeFileName = "aot-recipe.json";
    public const string PreloadRomDir = "data/rom";
    public const string SerialNumber = "SLUS-01115";
    public const string EntryAssembly = "MeadowValley-BackToEarth-SlateOne-04.recomp.dll";
    public const string DefaultBootExecutable = "SLUS_011.15";
    public const string ModuleTypeName = "HMBackToNatureRecomp.Module.HMBackToNatureGameModule";

    public const int SlusExeId = 0;
    public const int TitlePart10ExeId = 2;
    public const int CorePart11ExeId = 3;

    public const uint ResidentRamBase = 0x80010000U;
    public const uint ResidentTextStart = 0x80011270U;
    public const uint ResidentTextEnd = 0x80048B10U;
    public const uint ResidentPc0 = 0x80011278U;
    public const string ResidentTextSha256Hex = "5814cf30b806dada1fde941102f21134d6dc73c981c61050841730c91d955ffd";

    public const uint SlotARamBase = 0x800B7E20U;
    public const uint SlotBRamBase = 0x8012DDE8U;
    public const uint Part11BssTailOverlapStart = 0x8012DDE8U;
    public const uint Part11BssTailOverlapEnd = 0x8012DE20U;

    public const int OverlaySlotACount = 11;
    public const int OverlaySlotBCount = 2;
    public const int TotalLiftedModules = 14;
    public const int TotalNamedFunctions = 2575;

    public const int AFileHeaderSizeBytes = 132;
    public const int AFileOffsetCount = 33;
    public const int AFilePartitionCount = 32;
    public const int AFileTotalSizeBytes = 133_935_104;

    // Guest RAM instrumentation & gameplay-context predicate addresses (Tier R D4/S4 verified)
    public const uint VSyncStrideAddr = 0x8005E274U; // 0($gp)
    public const uint ActiveOverlayIdAddr = 0x8005E39CU;
    public const uint SubmodeStateAddr = 0x80070CC0U; // 0 in case 2; 4 in case 6
    public const uint DialogueActiveAddr = 0x8006C904U; // g_core_submode_state (u8: 0 = idle, 1..6 = dialogue window open/closing)
    public const uint CoreEngineFlags0Addr = 0x8006C844U; // g_core_engine_flags0 (0x18000000 = Part 11 UI modal/menu/transition lock)
    public const uint CoreEngineUiModalMask = 0x18000000U;
    public const uint PadHeldStateAddr = 0x8005E874U; // HmPadState.held
    public const uint PlayerStatusFlagsAddr = 0x80071A6CU; // g_core_player_state.flags (0x20000000 = free-roam action anim substate, not modal UI)
    public const uint Part11UiStateAddr = 0x80126FE0U; // u32
    public const uint Part11UiMenuModeAddr = 0x801273DCU; // s32
    public const uint Part11MapUiModalAddr = 0x80128420U; // u16
    public const uint HudInventoryStateAddr = 0x8012D52CU; // s32
    public const uint ShopMenuStateAddr = 0x8012D79CU; // s32
    public const uint EventScriptCtxAddr = 0x800A0378U; // HmEventScriptCtx (+0x04 scene_flags, +0x118 script_state)
    public const uint TitlePhaseAddr = 0x800C4A24U; // u16 Title menu phase (7 = Menu Select)
    public const uint FarmerPosAddr = 0x80071B00U; // HmPlayerState.pos_x/y/z (0x80071A00 + 0x100)
    public const uint CoopAnimalsAddr = 0x800742ECU; // HmAnimalRecord[10], stride 0xB4, flags u16 +0x00, pos +0x30
    public const uint BarnNpcActorsAddr = 0x800749F4U; // HmNpcActor[20], stride 0xB8, flags u16 +0x02, pos +0x10

    public static readonly IReadOnlyList<Slus01115BinarySpec> Binaries =
    [
        new(0, "SLUS_011.15", -1, 0x00, "Resident", ResidentRamBase, ResidentTextStart, ResidentTextEnd, 227_488, 323_584, 428, ResidentTextSha256Hex, false),
        new(1, "OVL_part08_id04.EXE", 8, 0x04, "Slot A", SlotARamBase, 0x800B8014U, 0x800B8500U, 1_260, 2_048, 5, "1187fb375881d05d482751f0fb9a8155bf55be900ff2a2e44d3d75385e1429a3", true),
        new(2, "OVL_part10_id05.EXE", 10, 0x05, "Slot A", SlotARamBase, 0x800B889CU, 0x800BB7BCU, 12_064, 16_384, 23, "5a57095fa8f06baf0dee426396799048ee2d637c6135a9b7cee6fb19e8cc4123", true),
        new(3, "OVL_part11_id06.EXE", 11, 0x06, "Slot A", SlotARamBase, 0x800BBC34U, 0x80121780U, 416_588, 483_328, 1_541, "14e0b2aacee45213a058b22523401dc624873ceeff0520f9414315c0f4d86bec", true),
        new(4, "OVL_part15_id10.EXE", 15, 0x10, "Slot B", SlotBRamBase, 0x8012E15CU, 0x80137584U, 37_928, 98_304, 138, "83a728b658ea9c5b69810ae622625f57c50957bf17e4eb920b6ef70c5bef11ec", true),
        new(5, "OVL_part17_id07.EXE", 17, 0x07, "Slot A", SlotARamBase, 0x800B7E38U, 0x800BB454U, 13_852, 26_624, 61, "44e8fe24cdbfd489c12d9d45afb62aa52fb859a3d98b40575ea6492fbaf23365", true),
        new(6, "OVL_part19_id08.EXE", 19, 0x08, "Slot A", SlotARamBase, 0x800B7ED8U, 0x800BBD74U, 16_028, 32_768, 76, "2338853e01bd0ad2d4bfa82be4d6d0b3d05145260a0f413e7191df11b3faf99e", true),
        new(7, "OVL_part21_id09.EXE", 21, 0x09, "Slot A", SlotARamBase, 0x800B7E3CU, 0x800BBA84U, 15_432, 36_864, 67, "9b4aac3ded3ee9b58b8418241a722c9bf35b58e2e76c2c4ab764ef7e872e1c4a", true),
        new(8, "OVL_part23_id0a.EXE", 23, 0x0A, "Slot A", SlotARamBase, 0x800B7EA4U, 0x800BB860U, 14_780, 34_816, 55, "449d87db27f394ed2054ac74d697c094b57e4bf615f65cce3040ef91f41b898f", true),
        new(9, "OVL_part25_id0b.EXE", 25, 0x0B, "Slot A", SlotARamBase, 0x800B7EB4U, 0x800BBB40U, 15_500, 34_816, 65, "c69b1211830881fe3b9b3eacce378cae65bb50476d3c2674ea2dd8bd0897a747", true),
        new(10, "OVL_part27_id0c.EXE", 27, 0x0C, "Slot A", SlotARamBase, 0x800B7EECU, 0x800BAC60U, 11_636, 57_344, 53, "c236f676b8d3224c944851576576c3feab97cd0e5a844614be2fc30cfa69a3ac", true),
        new(11, "OVL_part28_id0d.EXE", 28, 0x0D, "Slot A", SlotARamBase, 0x800B7E24U, 0x800B936CU, 5_448, 12_288, 27, "4f9f7cedeb4b8ea6b9a1b5197811bb846d578b1e37b1b7c6ab391fe8c919f2ad", true),
        new(12, "OVL_part30_id0f.EXE", 30, 0x0F, "Slot B", SlotBRamBase, 0x8012EFECU, 0x80133F70U, 20_356, 28_672, 30, "15d8a51448b7b28ee9fecbff0c0d4d3ef8c35e3320b21b70475b733586fafe33", true),
        new(13, "OVL_part31_id0e.EXE", 31, 0x0E, "Slot A", SlotARamBase, 0x800B7FCCU, 0x800B87F0U, 2_084, 4_096, 6, "b3c591b5bbc033be05fc5d54eba90567e20ad3b1113726ce859a3e64b47bcab1", true)
    ];

    public static Slus01115BinarySpec? TryGetBinaryByExeId(int exeId)
    {
        foreach (var spec in Binaries)
            if (spec.ExeId == exeId) return spec;
        return null;
    }

    public static ReStationModuleManifest CreateDefaultManifest() => new()
    {
        SchemaVersion = SchemaVersion,
        ModuleId = ModuleId,
        Title = Title,
        DisplayName = DisplayName,
        PlatformId = PlatformId,
        Version = Version,
        EngineId = EngineId,
        EngineVersion = EngineVersion,
        CompatibleEngineTrack = CompatibleEngineTrack,
        SupportedEngineTracks = SupportedEngineTracks,
        ExecutionTierMode = ExecutionTierMode,
        AotRecipe = AotRecipeFileName,
        PreloadRomDir = PreloadRomDir,
        SerialNumber = SerialNumber,
        EntryAssembly = EntryAssembly,
        DefaultBootExecutable = DefaultBootExecutable,
        ModuleTypeName = ModuleTypeName,
        DefaultFramerateMode = RecompTimingMode.LockedCap
    };
}
