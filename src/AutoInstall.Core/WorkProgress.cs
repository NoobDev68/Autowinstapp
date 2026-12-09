namespace AutoInstall.Core;

/// <summary>
/// Progress reported by long-running operations such as component setup or
/// building an ISO image.
/// </summary>
public readonly record struct WorkProgress(string Status, int? Percent);
