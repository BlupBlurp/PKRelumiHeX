namespace PKHeX.Core;

/// <summary>
/// Shared event flag and work storage access for BDSP and Relumi saves.
/// </summary>
public interface IFlagWork8b : IEventFlag, ISystemFlag, IEventWork<int>;
