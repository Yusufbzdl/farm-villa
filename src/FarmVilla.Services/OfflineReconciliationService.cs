namespace FarmVilla.Services;

public sealed record OfflineReconciliationResult(
    bool Accepted,
    double ApprovedElapsedSeconds,
    bool WasClampedByMaxWindow,
    bool WasClockTamperDetected,
    long NewSaveVersion,
    string Reason);

/// <summary>
/// Server-authoritative UTC reconciliation for offline progress and idempotent reward claims.
/// Prevents device clock rollback/forward-jump exploits and duplicate reward claims.
/// </summary>
public sealed class OfflineReconciliationService
{
    public TimeSpan MaxOfflineSimulationWindow { get; init; } = TimeSpan.FromHours(12);
    private readonly HashSet<string> _claimedRewardIds = new(StringComparer.OrdinalIgnoreCase);

    public OfflineReconciliationResult Reconcile(
        DateTimeOffset lastVerifiedServerUtc,
        DateTimeOffset currentServerUtc,
        DateTimeOffset clientReportedUtc,
        long currentSaveVersion,
        long expectedSaveVersion)
    {
        if (currentSaveVersion != expectedSaveVersion)
        {
            return new OfflineReconciliationResult(
                false,
                0,
                false,
                false,
                currentSaveVersion,
                "Kayıt sürümü çakışması: sunucu sürümü önceliklidir.");
        }

        // Clock rollback check (client or server time earlier than last verified)
        if (clientReportedUtc < lastVerifiedServerUtc || currentServerUtc < lastVerifiedServerUtc)
        {
            return new OfflineReconciliationResult(
                true,
                0,
                false,
                true,
                currentSaveVersion + 1,
                "Cihaz saati geri alınmış; son doğrulanan sunucu zamanı korundu.");
        }

        // Authoritative elapsed time is ALWAYS bounded by server UTC, never trusting client forward-jump
        var serverElapsed = currentServerUtc - lastVerifiedServerUtc;
        var clientJump = clientReportedUtc - currentServerUtc;
        var tamperDetected = clientJump > TimeSpan.FromMinutes(5);

        var clamped = serverElapsed > MaxOfflineSimulationWindow;
        var approved = clamped ? MaxOfflineSimulationWindow : serverElapsed;

        return new OfflineReconciliationResult(
            true,
            Math.Max(0, approved.TotalSeconds),
            clamped,
            tamperDetected,
            currentSaveVersion + 1,
            tamperDetected
                ? "Cihaz saati ileri sıçraması sunucu UTC zamanı ile sınırlandırıldı."
                : clamped
                    ? "Uzun çevrimdışı süre izin verilen pencere ile sınırlandırıldı."
                    : "Çevrimdışı ilerleme doğrulandı.");
    }

    public bool TryClaimRewardOnce(string rewardId)
    {
        if (string.IsNullOrWhiteSpace(rewardId)) return false;
        return _claimedRewardIds.Add(rewardId);
    }
}
