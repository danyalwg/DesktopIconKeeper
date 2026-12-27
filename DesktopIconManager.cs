using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopIconKeeper;

internal sealed class DesktopIconManager
{
    private const int LvmFirst = 0x1000;
    private const int LvmGetItemCount = LvmFirst + 4;
    private const int LvmGetItemTextW = LvmFirst + 115;
    private const int LvmGetItemPosition = LvmFirst + 16;
    private const int LvmSetItemPosition = LvmFirst + 15;
    private const int LvmGetItemSpacing = LvmFirst + 51;
    private const int LvifText = 0x0001;
    private const int ProcessVmOperation = 0x0008;
    private const int ProcessVmRead = 0x0010;
    private const int ProcessVmWrite = 0x0020;
    private const int MemCommit = 0x1000;
    private const int MemRelease = 0x8000;
    private const int PageReadWrite = 0x04;

    public IReadOnlyList<DesktopIcon> GetIcons()
    {
        IntPtr listView = GetDesktopListView();
        int count = (int)SendMessage(listView, LvmGetItemCount, IntPtr.Zero, IntPtr.Zero);
        List<DesktopIcon> icons = new(count);

        for (int index = 0; index < count; index++)
        {
            string name = GetItemText(listView, index);
            Point position = GetItemPosition(listView, index);
            icons.Add(new DesktopIcon(index, name, position.X, position.Y));
        }

        return icons;
    }

    public void SaveCurrentLeftLayout(LayoutStore store)
    {
        Rectangle desktop = GetDesktopBounds();
        List<SavedIcon> leftIcons = GetIcons()
            .Where(icon => icon.X < desktop.Width / 2)
            .OrderBy(icon => icon.Y)
            .ThenBy(icon => icon.X)
            .Select(icon => new SavedIcon { Name = icon.Name, X = icon.X, Y = icon.Y })
            .ToList();

        IconSnapshot existing = store.Load();
        existing.LeftIcons = leftIcons;
        store.Save(existing);
    }

    public void RestoreSavedLayout(IconSnapshot snapshot)
    {
        IReadOnlyList<DesktopIcon> icons = GetIcons();
        Dictionary<string, Queue<DesktopIcon>> iconsByName = icons
            .GroupBy(icon => icon.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => new Queue<DesktopIcon>(group), StringComparer.OrdinalIgnoreCase);

        HashSet<int> placedIndexes = [];
        ApplySavedLeftIcons(snapshot.LeftIcons, iconsByName, placedIndexes);

        ArrangeRightSide(icons.Where(icon => !placedIndexes.Contains(icon.Index)).ToList());
        Thread.Sleep(250);

        IReadOnlyList<DesktopIcon> refreshedIcons = GetIcons();
        Dictionary<string, Queue<DesktopIcon>> refreshedIconsByName = refreshedIcons
            .GroupBy(icon => icon.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => new Queue<DesktopIcon>(group), StringComparer.OrdinalIgnoreCase);

        ApplySavedLeftIcons(snapshot.LeftIcons, refreshedIconsByName, []);
    }

    public void OrganizeDesktop(IconSnapshot snapshot)
    {
        RestoreSavedLayout(snapshot);
    }

    private void ApplySavedLeftIcons(
        IEnumerable<SavedIcon> savedIcons,
        Dictionary<string, Queue<DesktopIcon>> iconsByName,
        HashSet<int> placedIndexes)
    {
        foreach (SavedIcon savedIcon in savedIcons)
        {
            if (iconsByName.TryGetValue(savedIcon.Name, out Queue<DesktopIcon>? matches) && matches.Count > 0)
            {
                DesktopIcon icon = matches.Dequeue();
                SetIconPosition(icon.Index, savedIcon.X, savedIcon.Y);
                placedIndexes.Add(icon.Index);
            }
        }
    }

    private void ArrangeRightSide(IReadOnlyList<DesktopIcon> icons)
    {
        if (icons.Count == 0)
        {
            return;
        }

        Rectangle desktop = GetDesktopBounds();
        Size spacing = GetIconSpacing();
        int columnWidth = Math.Max(spacing.Width, 1);
        int rowHeight = Math.Max(spacing.Height, 1);
        int maxRows = Math.Max(1, desktop.Height / rowHeight);
        int gridOriginX = GetGridOrigin(icons.Select(icon => icon.X), desktop.Left, columnWidth);
        int gridOriginY = GetGridOrigin(icons.Select(icon => icon.Y), desktop.Top, rowHeight);
        int leftLimitX = SnapUpToGrid(desktop.Left + (desktop.Width / 2), gridOriginX, columnWidth);
        int rightEdgeX = SnapDownToGrid(desktop.Right - columnWidth, gridOriginX, columnWidth);
        Dictionary<string, string> itemTypes = GetDesktopItemTypes();

        List<DesktopIcon> sortedIcons = icons
            .OrderBy(icon => itemTypes.GetValueOrDefault(icon.Name, string.Empty), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(icon => icon.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        List<(DesktopIcon Icon, Point Target)> placements = new(sortedIcons.Count);
        for (int item = 0; item < sortedIcons.Count; item++)
        {
            int column = item / maxRows;
            int row = item % maxRows;
            int x = Math.Max(leftLimitX, rightEdgeX - (column * columnWidth));
            int y = gridOriginY + (row * rowHeight);
            placements.Add((sortedIcons[item], new Point(x, y)));
        }

        ApplyRightSidePositions(placements, leftLimitX, rightEdgeX, gridOriginY, columnWidth, rowHeight, maxRows);
    }

    private void ApplyRightSidePositions(
        IReadOnlyList<(DesktopIcon Icon, Point Target)> placements,
        int leftLimitX,
        int rightEdgeX,
        int gridOriginY,
        int columnWidth,
        int rowHeight,
        int maxRows)
    {
        Dictionary<int, Point> positions = placements.ToDictionary(
            placement => placement.Icon.Index,
            placement => new Point(placement.Icon.X, placement.Icon.Y));
        Dictionary<Point, int> occupiedPositions = positions.ToDictionary(pair => pair.Value, pair => pair.Key);
        HashSet<Point> targetPositions = placements.Select(placement => placement.Target).ToHashSet();

        Point? bufferPosition = null;
        for (int x = rightEdgeX; x >= leftLimitX && bufferPosition is null; x -= columnWidth)
        {
            for (int row = 0; row < maxRows; row++)
            {
                Point candidate = new(x, gridOriginY + (row * rowHeight));
                if (!occupiedPositions.ContainsKey(candidate) && !targetPositions.Contains(candidate))
                {
                    bufferPosition = candidate;
                    break;
                }
            }
        }

        foreach ((DesktopIcon icon, Point target) in placements)
        {
            Point current = positions[icon.Index];
            if (current == target)
            {
                continue;
            }

            if (bufferPosition is Point buffer && occupiedPositions.TryGetValue(target, out int displacedIndex))
            {
                MoveIcon(displacedIndex, target, buffer, positions, occupiedPositions);
                MoveIcon(icon.Index, current, target, positions, occupiedPositions);
                MoveIcon(displacedIndex, buffer, current, positions, occupiedPositions);
            }
            else
            {
                MoveIcon(icon.Index, current, target, positions, occupiedPositions);
            }
        }
    }

    private void MoveIcon(
        int index,
        Point from,
        Point to,
        Dictionary<int, Point> positions,
        Dictionary<Point, int> occupiedPositions)
    {
        SetIconPosition(index, to.X, to.Y);
        occupiedPositions.Remove(from);
        occupiedPositions[to] = index;
        positions[index] = to;
    }

    private static Dictionary<string, string> GetDesktopItemTypes()
    {
        Dictionary<string, string> itemTypes = new(StringComparer.OrdinalIgnoreCase);
        Type? shellType = Type.GetTypeFromProgID("Shell.Application");
        if (shellType is null)
        {
            return itemTypes;
        }

        object? shell = null;
        object? desktop = null;
        object? items = null;

        try
        {
            shell = Activator.CreateInstance(shellType);
            if (shell is null)
            {
                return itemTypes;
            }

            dynamic shellDispatch = shell;
            desktop = shellDispatch.NameSpace(0);
            if (desktop is null)
            {
                return itemTypes;
            }

            dynamic desktopDispatch = desktop;
            items = desktopDispatch.Items();
            if (items is null)
            {
                return itemTypes;
            }

            dynamic itemsDispatch = items;
            for (int index = 0; index < itemsDispatch.Count; index++)
            {
                object? item = null;
                try
                {
                    item = itemsDispatch.Item(index);
                    if (item is null)
                    {
                        continue;
                    }

                    dynamic itemDispatch = item;
                    string name = itemDispatch.Name ?? string.Empty;
                    string itemType = itemDispatch.Type ?? string.Empty;
                    if (name.Length > 0)
                    {
                        itemTypes.TryAdd(name, itemType);
                    }
                }
                finally
                {
                    ReleaseComObject(item);
                }
            }
        }
        catch (COMException)
        {
            // Name sorting remains a stable fallback if Explorer's metadata is unavailable.
        }
        finally
        {
            ReleaseComObject(items);
            ReleaseComObject(desktop);
            ReleaseComObject(shell);
        }

        return itemTypes;
    }

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            Marshal.FinalReleaseComObject(value);
        }
    }

    private static Rectangle GetDesktopBounds()
    {
        return Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
    }

    private static int GetGridOrigin(IEnumerable<int> positions, int fallback, int spacing)
    {
        List<int> validPositions = positions
            .Where(position => position >= 0)
            .ToList();

        if (validPositions.Count == 0)
        {
            return fallback;
        }

        return validPositions
            .Select(position => position % spacing)
            .GroupBy(remainder => remainder)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .First()
            .Key;
    }

    private static int SnapDownToGrid(int value, int origin, int spacing)
    {
        return origin + (int)Math.Floor((value - origin) / (double)spacing) * spacing;
    }

    private static int SnapUpToGrid(int value, int origin, int spacing)
    {
        return origin + (int)Math.Ceiling((value - origin) / (double)spacing) * spacing;
    }

    private Size GetIconSpacing()
    {
        IntPtr listView = GetDesktopListView();
        int packed = (int)SendMessage(listView, LvmGetItemSpacing, IntPtr.Zero, IntPtr.Zero);
        int width = packed & 0xFFFF;
        int height = (packed >> 16) & 0xFFFF;
        return new Size(width, height);
    }

    private void SetIconPosition(int index, int x, int y)
    {
        IntPtr listView = GetDesktopListView();
        nint packedPosition = (y << 16) | (x & 0xFFFF);
        SendMessage(listView, LvmSetItemPosition, (IntPtr)index, (IntPtr)packedPosition);
    }

    private static Point GetItemPosition(IntPtr listView, int index)
    {
        using ExplorerMemory memory = ExplorerMemory.Allocate(listView, Marshal.SizeOf<Point>());
        SendMessage(listView, LvmGetItemPosition, (IntPtr)index, memory.RemoteAddress);

        byte[] buffer = memory.Read(Marshal.SizeOf<Point>());
        int x = BitConverter.ToInt32(buffer, 0);
        int y = BitConverter.ToInt32(buffer, 4);
        return new Point(x, y);
    }

    private static string GetItemText(IntPtr listView, int index)
    {
        const int maxChars = 512;
        int pointerSize = IntPtr.Size;
        int lvItemSize = pointerSize == 8 ? 56 : 40;
        int textOffset = lvItemSize;
        int textBytes = maxChars * 2;
        int allocationSize = lvItemSize + textBytes;

        using ExplorerMemory memory = ExplorerMemory.Allocate(listView, allocationSize);

        byte[] item = new byte[allocationSize];
        WriteInt32(item, 0, LvifText);
        WriteInt32(item, 4, index);
        WriteInt32(item, 8, 0);
        WritePointer(item, pointerSize == 8 ? 24 : 20, memory.RemoteAddress + textOffset);
        WriteInt32(item, pointerSize == 8 ? 32 : 24, maxChars);

        memory.Write(item);
        SendMessage(listView, LvmGetItemTextW, (IntPtr)index, memory.RemoteAddress);

        byte[] result = memory.Read(allocationSize);
        string text = Encoding.Unicode.GetString(result, textOffset, textBytes);
        int nullIndex = text.IndexOf('\0');
        return nullIndex >= 0 ? text[..nullIndex] : text;
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        BitConverter.GetBytes(value).CopyTo(buffer, offset);
    }

    private static void WritePointer(byte[] buffer, int offset, IntPtr value)
    {
        if (IntPtr.Size == 8)
        {
            BitConverter.GetBytes(value.ToInt64()).CopyTo(buffer, offset);
        }
        else
        {
            BitConverter.GetBytes(value.ToInt32()).CopyTo(buffer, offset);
        }
    }

    private static IntPtr GetDesktopListView()
    {
        IntPtr progman = FindWindow("Progman", null);
        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, SendMessageTimeoutFlags.Normal, 1000, out _);

        IntPtr desktop = FindDesktopListView(progman);
        if (desktop != IntPtr.Zero)
        {
            return desktop;
        }

        IntPtr worker = IntPtr.Zero;
        do
        {
            worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null);
            desktop = FindDesktopListView(worker);
            if (desktop != IntPtr.Zero)
            {
                return desktop;
            }
        }
        while (worker != IntPtr.Zero);

        throw new InvalidOperationException("Could not find the Windows desktop icon view.");
    }

    private static IntPtr FindDesktopListView(IntPtr parent)
    {
        if (parent == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr shellView = FindWindowEx(parent, IntPtr.Zero, "SHELLDLL_DefView", null);
        return shellView == IntPtr.Zero
            ? IntPtr.Zero
            : FindWindowEx(shellView, IntPtr.Zero, "SysListView32", "FolderView");
    }

    private sealed class ExplorerMemory : IDisposable
    {
        private readonly IntPtr _processHandle;

        private ExplorerMemory(IntPtr processHandle, IntPtr remoteAddress)
        {
            _processHandle = processHandle;
            RemoteAddress = remoteAddress;
        }

        public IntPtr RemoteAddress { get; }

        public static ExplorerMemory Allocate(IntPtr windowHandle, int size)
        {
            GetWindowThreadProcessId(windowHandle, out int processId);
            IntPtr processHandle = OpenProcess(ProcessVmOperation | ProcessVmRead | ProcessVmWrite, false, processId);
            if (processHandle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not open Explorer process memory.");
            }

            IntPtr remoteAddress = VirtualAllocEx(processHandle, IntPtr.Zero, (UIntPtr)size, MemCommit, PageReadWrite);
            if (remoteAddress == IntPtr.Zero)
            {
                CloseHandle(processHandle);
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not allocate Explorer process memory.");
            }

            return new ExplorerMemory(processHandle, remoteAddress);
        }

        public void Write(byte[] data)
        {
            if (!WriteProcessMemory(_processHandle, RemoteAddress, data, data.Length, out _))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not write Explorer process memory.");
            }
        }

        public byte[] Read(int bytesToRead)
        {
            byte[] buffer = new byte[bytesToRead];
            if (!ReadProcessMemory(_processHandle, RemoteAddress, buffer, buffer.Length, out _))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read Explorer process memory.");
            }

            return buffer;
        }

        public void Dispose()
        {
            if (RemoteAddress != IntPtr.Zero)
            {
                VirtualFreeEx(_processHandle, RemoteAddress, UIntPtr.Zero, MemRelease);
            }

            if (_processHandle != IntPtr.Zero)
            {
                CloseHandle(_processHandle);
            }
        }
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? windowName);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string? windowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessage(IntPtr windowHandle, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr windowHandle,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        SendMessageTimeoutFlags flags,
        int timeout,
        out IntPtr result);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowThreadProcessId(IntPtr windowHandle, out int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAllocEx(IntPtr processHandle, IntPtr address, UIntPtr size, int allocationType, int protect);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualFreeEx(IntPtr processHandle, IntPtr address, UIntPtr size, int freeType);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(IntPtr processHandle, IntPtr baseAddress, byte[] buffer, int size, out IntPtr bytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(IntPtr processHandle, IntPtr baseAddress, byte[] buffer, int size, out IntPtr bytesWritten);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [Flags]
    private enum SendMessageTimeoutFlags
    {
        Normal = 0x0000
    }
}
