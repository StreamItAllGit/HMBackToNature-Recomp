// @module: HMBackToNatureRecomp.Tests.V034MemCardSaveRegressionTests
// @purpose: Verifies v0.3.4 upgrade to reSlate v0.3.2 / reEngine v0.5.0 / Foundation v0.5.2 and BIOS A0:0x1A strncpy persistence for BASLUS-01115-FARM0 4-block diary saves.
// @depends-on: Xunit, HMBackToNatureRecomp.Module, HMBackToNatureRecomp.Installer, reStation.Contracts, reStation.Core
// @exports: V034MemCardSaveRegressionTests

using System.Buffers.Binary;
using System.Text;
using HMBackToNatureRecomp.Installer;
using HMBackToNatureRecomp.Module.Contracts;
using reEngine.Core.Bootstrap;
using reStation.Contracts;
using reStation.Core;
using reStation.Core.Bios;
using reStation.Core.Cpu;
using reStation.Core.Gpu;
using Xunit;

namespace HMBackToNatureRecomp.Tests;

public sealed class V034MemCardSaveRegressionTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "hmbtn-v034-memcard-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static void WriteAsciiCString(PsxCpu cpu, uint addr, string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);
        for (int i = 0; i < bytes.Length; i++)
        {
            cpu.Bus.Write8(addr + (uint)i, bytes[i]);
        }

        cpu.Bus.Write8(addr + (uint)bytes.Length, 0);
    }

    [Fact]
    public void BundledSdkVersions_Match050_040_070()
    {
        Assert.Equal("0.6.0-alpha.1", Slus01115ModuleConstants.Version);
        Assert.Equal("0.4.0", Slus01115ModuleConstants.EngineVersion);
        Assert.Equal("0.4.0", ReStationEngineInfo.Version);
        Assert.Equal("0.4.0", InstallerBootstrapHelper.BundledReSlateVersion);
        Assert.Equal("0.7.0", ReEnginePackagingConstants.Version);
        Assert.Equal("0.7.0", InstallerBootstrapHelper.BundledReEngineVersion);
    }

    [Fact]
    public void DiarySaveSlotCreation_WithBiosStrncpy_PersistsBaslus01115Farm0()
    {
        Directory.CreateDirectory(_tempRoot);
        using var cpu = new PsxCpu(new RecompSettings(), _tempRoot, new SoftwareCpuRenderBackend());
        cpu.Bios.MemCard.Format(0);

        const uint nameSrc = 0x80025000U;
        const string saveName = "BASLUS-01115-FARM0";
        WriteAsciiCString(cpu, nameSrc, saveName);

        const uint dirBuf = 0x80030000U;
        for (int blk = 1; blk <= 4; blk++)
        {
            for (uint i = 0; i < MemCardMcrStore.SectorSize; i++)
            {
                cpu.Bus.Write8(dirBuf + i, 0);
            }

            uint alloc = blk switch { 1 => 0x51U, 4 => 0x53U, _ => 0x52U };
            uint nextBlk = blk < 4 ? (uint)blk : 0xFFFFU;
            cpu.Bus.Write32(dirBuf + 0x00U, alloc);
            cpu.Bus.Write32(dirBuf + 0x04U, blk == 1 ? 0x8000U : 0U);
            cpu.Bus.Write16(dirBuf + 0x08U, (ushort)nextBlk);

            if (blk == 1)
            {
                cpu.R[4] = dirBuf + 0x0AU;
                cpu.R[5] = nameSrc;
                cpu.R[6] = 20;
                cpu.R[9] = 0x1A;
                cpu.Bios.HandleVectorCall(0xA0U);
                Assert.Equal(dirBuf + 0x0AU, cpu.R[2]);
            }

            byte xor = 0;
            for (uint i = 0; i < 127; i++)
            {
                xor ^= cpu.Bus.Read8(dirBuf + i);
            }
            cpu.Bus.Write8(dirBuf + 127U, xor);

            cpu.R[4] = 0x00U;
            cpu.R[5] = (uint)blk;
            cpu.R[6] = dirBuf;
            cpu.R[9] = 0x4E;
            cpu.Bios.HandleVectorCall(0xB0U);
        }

        const uint pathAddr = 0x80026000U;
        WriteAsciiCString(cpu, pathAddr, "bu00:" + saveName);
        cpu.R[4] = pathAddr;
        cpu.R[5] = 0x8001U;
        cpu.R[9] = 0x32;
        cpu.Bios.HandleVectorCall(0xB0U);
        uint fd = cpu.R[2];
        Assert.NotEqual(0xFFFFFFFFU, fd);

        const uint payloadAddr = 0x80040000U;
        byte[] expected = new byte[0x8000];
        BinaryPrimitives.WriteUInt32LittleEndian(expected, 0x4D524146U);
        expected[0x04] = 1; // Year 1
        expected[0x05] = 0; // Spring
        expected[0x06] = 15; // Day 15
        for (int i = 0; i < expected.Length; i++)
        {
            cpu.Bus.Write8(payloadAddr + (uint)i, expected[i]);
        }

        cpu.R[4] = fd;
        cpu.R[5] = payloadAddr;
        cpu.R[6] = 0x8000U;
        cpu.R[9] = 0x35;
        cpu.Bios.HandleVectorCall(0xB0U);
        Assert.Equal(0U, cpu.R[2]);

        cpu.R[4] = fd;
        cpu.R[9] = 0x36;
        cpu.Bios.HandleVectorCall(0xB0U);
        Assert.Equal(fd, cpu.R[2]);
        cpu.Bios.MemCard.Flush();

        byte[]? readBack = cpu.Bios.MemCard.ReadFile("bu00:" + saveName);
        Assert.NotNull(readBack);
        Assert.Equal(expected, readBack);
    }
}
