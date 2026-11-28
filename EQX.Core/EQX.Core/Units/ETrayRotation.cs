namespace EQX.Core.Units
{
    /// <summary>
    /// Cell index direction, starting from the corner set by <see cref="ETrayOrientation"/>.
    /// </summary>
    public enum ETrayRotation
    {
        /// <summary>
        /// Index runs along a row, then moves to the next row (default)
        /// </summary>
        Horizontal = 0,
        /// <summary>
        /// Index runs along a column, then moves to the next column
        /// </summary>
        Vertical = 1,
    }
}
