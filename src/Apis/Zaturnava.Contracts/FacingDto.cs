namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// Which way a piece faces, as a step in board units (as <see cref="CellDto"/>'s X and Y): toward the next cell
/// forward of it.
/// </summary>
public sealed record FacingDto(double X, double Y);
