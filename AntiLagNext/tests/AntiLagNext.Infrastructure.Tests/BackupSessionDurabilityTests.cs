using AntiLagNext.Core.Models;
using AntiLagNext.Infrastructure.Safety;
using FluentAssertions;
using Xunit;

namespace AntiLagNext.Infrastructure.Tests;

public sealed class BackupSessionDurabilityTests
{
    [Fact]
    public void Snapshots_are_available_to_a_new_service_before_commit()
    {
        var applyingProcess = new BackupService();
        Guid sessionId = applyingProcess.BeginSession("crash-recovery-test", null);

        applyingProcess.SnapshotRegistryValue(sessionId, new RegistryBackupEntry
        {
            Hive = "HKCU",
            KeyPath = @"Software\AntiLagNext\CrashRecoveryTest",
            ValueName = "OriginalValue",
            ValueKind = (int)Microsoft.Win32.RegistryValueKind.DWord,
            SerializedValue = "42",
            WasMissing = false
        });
        applyingProcess.SnapshotPowerValue(sessionId, new PowerBackupEntry
        {
            SchemeGuid = Guid.NewGuid().ToString(),
            SubGroupGuid = Guid.NewGuid().ToString(),
            SettingGuid = Guid.NewGuid().ToString(),
            IsAc = true,
            OriginalValue = 75
        });
        applyingProcess.SnapshotService(sessionId, new ServiceBackupEntry
        {
            ServiceName = "SysMain",
            OriginalStartType = 2,
            WasRunning = true
        });
        applyingProcess.SetRestorePointStatus(sessionId, created: true, error: null);

        // A fresh instance has no in-memory session dictionary, simulating a process restart.
        var restartedProcess = new BackupService();
        var loaded = restartedProcess.LoadBySessionId(sessionId);

        loaded.Success.Should().BeTrue();
        loaded.Value.Should().NotBeNull();
        var record = loaded.Value!;
        record.RegistryEntries.Should().ContainSingle(x =>
            x.ValueName == "OriginalValue" && x.SerializedValue == "42");
        record.PowerEntries.Should().ContainSingle(x => x.OriginalValue == 75);
        record.ServiceEntries.Should().ContainSingle(x =>
            x.ServiceName == "SysMain" && x.OriginalStartType == 2);
        record.SystemRestorePointCreated.Should().BeTrue();

        restartedProcess.Delete(record).Success.Should().BeTrue();
    }
}
