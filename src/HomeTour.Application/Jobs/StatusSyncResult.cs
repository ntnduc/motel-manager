namespace HomeTour.Application.Jobs;

/// <summary>Counts per rule of one status sync run (spec 8.4); also serialized into JobRun.Summary.</summary>
public class StatusSyncResult
{
    public int InvoicesOverdue { get; set; }
    public int ContractsActivated { get; set; }
    public int RoomsPendingDeposit { get; set; }
    public int ContractsEnded { get; set; }
    public int ContractsExpired { get; set; }
    public int ExpiredSettled { get; set; }
    public int Skipped { get; set; }
}
