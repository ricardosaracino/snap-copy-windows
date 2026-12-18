using System.IO.Compression;
using System.Runtime.InteropServices;

// By default, exercise the installed COM surrogate. --package tests the candidate DLL before installation.
// --invoke opens two generated sample files in the installed app. Older builds may upload immediately.
internal static class Program
{
    private static readonly Guid CommandId = new("f671511c-2c34-4ef6-bafe-de89cff5cb09");

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is not ([] or ["--invoke"] or ["--package", _]))
        {
            Console.Error.WriteLine("Use no arguments, --invoke, or --package <local build.msixupload|build.msix>.");
            return 2;
        }
        string directory = Path.Combine(Path.GetTempPath(), "SnapCopy-ShellTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        bool invoke = args is ["--invoke"];
        IntPtr library = IntPtr.Zero;
        IExplorerCommand command = null;
        try
        {
            Guid classId = CommandId;
            Guid interfaceId = typeof(IExplorerCommand).GUID;
            if (args is ["--package", string path])
            {
                string dll = ExtractCommand(path, directory);
                library = NativeLibrary.Load(dll);
                var getFactory = Marshal.GetDelegateForFunctionPointer<GetClassObject>(
                    NativeLibrary.GetExport(library, "DllGetClassObject"));
                Guid factoryId = typeof(IClassFactory).GUID;
                Check(getFactory(ref classId, ref factoryId, out IClassFactory factory));
                try { Check(factory.CreateInstance(IntPtr.Zero, ref interfaceId, out command)); }
                finally { Marshal.FinalReleaseComObject(factory); }
            }
            else
            {
                Check(Native.CoCreateInstance(ref classId, IntPtr.Zero, 4, ref interfaceId, out command));
            }
            Check(command.GetTitle(IntPtr.Zero, out string title));
            Assert(title == "Share with Snap Copy", "Menu title");
            Check(command.GetToolTip(IntPtr.Zero, out string tooltip));
            Assert(tooltip == "Review the selected files in Snap Copy before uploading.", "Preview before upload tooltip");
            Check(command.GetCanonicalName(out Guid canonical));
            Assert(canonical == CommandId, "Command identity");
            Check(command.GetFlags(out uint flags));
            Assert(flags == 0, "Direct command without a submenu");
            Check(command.GetIcon(IntPtr.Zero, out string icon));
            Assert(icon.EndsWith(",-101") && File.Exists(icon[..^5]), "Packaged icon resource");
            Check(command.GetState(IntPtr.Zero, false, out uint emptyState));
            Assert(emptyState == 2, "No selection is hidden");
            Assert(command.Invoke(IntPtr.Zero, IntPtr.Zero) < 0, "No selection cannot be invoked");

            string first = Path.Combine(directory, "Snap Copy sample.txt");
            string second = Path.Combine(directory, "Unicode café sample.unknownextension");
            File.WriteAllText(first, "Generated Snap Copy Explorer command test. No personal data.\n");
            File.WriteAllText(second, "Generated second file for multi-selection and Unicode filename testing.\n");
            string folder = Directory.CreateDirectory(Path.Combine(directory, "Folder")).FullName;

            CheckState(command, [first], 0, "A file is enabled");
            CheckState(command, [first, second], 0, "Multiple files and arbitrary extensions are enabled");
            CheckState(command, [folder], 2, "Folders are hidden");
            CheckState(command, [first, folder], 2, "Mixed file and folder selections are hidden");

            if (invoke)
            {
                using var selection = new Selection([first, second]);
                Check(command.Invoke(selection.Items, IntPtr.Zero));
                Console.WriteLine("PASS: Activated Snap Copy with two generated files.");
                Console.WriteLine("Sample folder retained for manual cleanup after testing: " + directory);
            }
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            if (command != null) Marshal.FinalReleaseComObject(command);
            if (library != IntPtr.Zero) NativeLibrary.Free(library);
            if (!invoke) Directory.Delete(directory, true);
        }
    }

    private static string ExtractCommand(string path, string directory)
    {
        using var archive = ZipFile.OpenRead(path);
        var msix = archive.Entries.SingleOrDefault(entry => entry.Name.EndsWith(".msix", StringComparison.OrdinalIgnoreCase));
        using var inner = msix == null ? null : new ZipArchive(msix.Open(), ZipArchiveMode.Read);
        var extension = (inner ?? archive).GetEntry("ShellExtension/SnapCopy.ShellExtension.dll")
            ?? throw new InvalidDataException("Missing Explorer command in the package.");
        string dll = Path.Combine(directory, "SnapCopy.ShellExtension.dll");
        extension.ExtractToFile(dll);
        return dll;
    }

    private static void CheckState(IExplorerCommand command, string[] paths, uint expected, string description)
    {
        using var selection = new Selection(paths);
        Check(command.GetState(selection.Items, false, out uint state));
        Assert(state == expected, description);
    }

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);
    private static void Assert(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
        Console.WriteLine("PASS: " + description);
    }

    private sealed class Selection : IDisposable
    {
        public IntPtr Items { get; }
        public Selection(string[] paths)
        {
            IntPtr[] pidls = new IntPtr[paths.Length];
            try
            {
                for (int index = 0; index < paths.Length; index++)
                    Check(Native.SHParseDisplayName(paths[index], IntPtr.Zero, out pidls[index], 0, out _));
                Check(Native.SHCreateShellItemArrayFromIDLists((uint)pidls.Length, pidls, out IntPtr items));
                Items = items;
            }
            finally
            {
                foreach (IntPtr pidl in pidls) if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
            }
        }
        public void Dispose() => Marshal.Release(Items);
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetClassObject(ref Guid classId, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IClassFactory factory);

    [ComImport, Guid("00000001-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClassFactory
    {
        [PreserveSig] int CreateInstance(IntPtr outer, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IExplorerCommand command);
        [PreserveSig] int LockServer([MarshalAs(UnmanagedType.Bool)] bool locked);
    }

    [ComImport, Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IExplorerCommand
    {
        [PreserveSig] int GetTitle(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] out string title);
        [PreserveSig] int GetIcon(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] out string icon);
        [PreserveSig] int GetToolTip(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] out string tooltip);
        [PreserveSig] int GetCanonicalName(out Guid name);
        [PreserveSig] int GetState(IntPtr items, [MarshalAs(UnmanagedType.Bool)] bool slow, out uint state);
        [PreserveSig] int Invoke(IntPtr items, IntPtr context);
        [PreserveSig] int GetFlags(out uint flags);
        [PreserveSig] int EnumSubCommands(out IntPtr commands);
    }

    private static class Native
    {
        [DllImport("ole32.dll", ExactSpelling = true)]
        internal static extern int CoCreateInstance(ref Guid classId, IntPtr outer, uint context, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IExplorerCommand command);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl, uint attributes, out uint actualAttributes);
        [DllImport("shell32.dll", ExactSpelling = true)]
        internal static extern int SHCreateShellItemArrayFromIDLists(uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IntPtr[] pidls, out IntPtr items);
    }
}
