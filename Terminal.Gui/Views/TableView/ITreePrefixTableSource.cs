namespace Terminal.Gui.Views;

/// <summary>An <see cref="ITableSource"/> whose cells can start with tree lines, which must stay on the left.</summary>
internal interface ITreePrefixTableSource
{
    /// <summary>Gets the tree lines and expand symbol that start the cell, or an empty string if it has none.</summary>
    /// <param name="row">The row of the cell.</param>
    /// <param name="col">The column of the cell.</param>
    string GetTreePrefix (int row, int col);
}
