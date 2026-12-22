using Askesis.SharedKernel;

namespace Askesis.Prosoche;

/// <summary>Public interface of the Prosoche module: the daily check-in.</summary>
public interface IProsocheModule
{
    /// <summary>The check-in of a local day, or null when the user did not submit one.</summary>
    Task<CheckIn?> GetCheckInAsync(LocalDay day, CancellationToken cancellationToken);
}
