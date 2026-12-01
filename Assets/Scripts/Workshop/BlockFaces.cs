namespace Kiva.Workshop
{
    // Bit planes are appended above the old data so four-finish levels and the
    // original white-face masks retain their serialized values.
    public enum BlockFaces
    {
        Rock = 0, WhiteLeft = 1, WhiteRight = 2, WhiteBottom = 4, WhiteTop = 8,
        WhiteBack = 16, WhiteFront = 32, AllWhite = 63
    }
}
