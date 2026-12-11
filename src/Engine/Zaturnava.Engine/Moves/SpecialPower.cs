namespace Net.NowhereAtAll.Zaturnava.Engine.Moves;

/// <summary>The special powers a move may use, for the board to mark each as itself.</summary>
public enum SpecialPower
{
    /// <summary>A leader castling with a rook, both moving.</summary>
    Castling,

    /// <summary>A leader taking an enemy leader along an open line, as Xiangqi's flying general.</summary>
    FlyingCapture,

    /// <summary>A pawn's first move of two cells.</summary>
    DoubleStep,

    /// <summary>A pawn taking <i>en passant</i> a piece that passed it.</summary>
    InPassing,

    /// <summary>A leader calling a face-off with an enemy leader it faces, each taken by the other side.</summary>
    FaceOff,
}
