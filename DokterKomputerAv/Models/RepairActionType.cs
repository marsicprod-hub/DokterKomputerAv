namespace SystemGuardian.Models;

public enum RepairActionType
{
    ClearTemporaryFiles,
    RunSystemFileCheck,
    RunDismRestoreHealth,
    RestartService,
    TerminateProcess,
    ClearApplicationCache
}
