namespace LanternLoop.Core
{
    /// <summary>Small on-device save. Both values must survive the app being killed.</summary>
    public interface ISaveStore
    {
        string PlayerId { get; set; }
        string PendingRequestId { get; set; }
    }
}
