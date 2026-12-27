namespace DesktopIconKeeper;

internal sealed class IconSnapshot
{
    public List<SavedIcon> LeftIcons { get; set; } = [];
    public string? LastRestoredBootId { get; set; }
}

internal sealed class SavedIcon
{
    public string Name { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
}
