using System.IO.Compression;
using System.Runtime.InteropServices;

// By default, exercise the installed COM surrogate. --package tests the candidate DLL before installation.
// --invoke opens two generated sample files in the installed app. They may upload to an open link.
internal static class Program
{
    private static readonly Guid CommandId = new("f671511c-2c34-4ef6-bafe-de89cff5cb09");
    private static readonly Guid ReceiveId = new("6938ed37-5e2c-4eb5-8287-41ac6330ce4f");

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
        IExplorerCommand receive = null;
        try
        {
            if (args is ["--package", string path])
            {
                string dll = ExtractCommand(path, directory);
                library = NativeLibrary.Load(dll);
            }
            command = CreateCommand(library, CommandId);
            receive = CreateCommand(library, ReceiveId);
            CheckCommandMetadata(command, CommandId, "Share with Snap Copy",
                "Upload automatically after approval. Files join the current link if a transfer is open.");
            CheckCommandMetadata(receive, ReceiveId, "Receive with Snap Copy",
                "Receive files in this folder with Standard Copy.");

            string first = Path.Combine(directory, "Snap Copy sample.txt");
            string second = Path.Combine(directory, "Unicode café sample.unknownextension");
            File.WriteAllText(first, "Generated Snap Copy Explorer command test. No personal data.\n");
            File.WriteAllText(second, "Generated second file for multi-selection and Unicode filename testing.\n");
            string folder = Directory.CreateDirectory(Path.Combine(directory, "Folder")).FullName;

            CheckState(command, [first], 0, "A file is enabled");
            CheckState(command, [first, second], 0, "Multiple files and arbitrary extensions are enabled");
            CheckState(command, [folder], 2, "Folders are hidden");
            CheckState(command, [directory, folder], 2, "Multiple folders are hidden");
            CheckState(command, [first, folder], 2, "Mixed file and folder selections are hidden");
            CheckState(command, [folder, first], 2, "Folder order does not affect file sharing");

            CheckState(receive, [folder], 0, "Receive is enabled on a single folder");
            CheckState(receive, [directory, folder], 2, "Receive is hidden on multiple folders");
            CheckState(receive, [first], 2, "Receive is hidden on files");
            CheckState(receive, [first, folder], 2, "Receive is hidden on mixed selections");

            if (invoke)
            {
                using var selection = new Selection([first, second]);
                CheckResult(command.Invoke(selection.Items, IntPtr.Zero));
                Console.WriteLine("PASS: Activated Snap Copy with two generated files.");
                Console.WriteLine("Sample folder retained for manual cleanup after testing: " + directory);
            }
            Summary("Explorer");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            if (receive != null) Marshal.FinalReleaseComObject(receive);
            if (command != null) Marshal.FinalReleaseComObject(command);
            if (library != IntPtr.Zero) NativeLibrary.Free(library);
            if (!invoke) Directory.Delete(directory, true);
        }
    }

    private static void CheckCommandMetadata(IExplorerCommand command, Guid id, string name, string description)
    {
        CheckResult(command.GetTitle(IntPtr.Zero, out string title));
        Check(title == name, $"{name} menu title");
        CheckResult(command.GetToolTip(IntPtr.Zero, out string tooltip));
        Check(tooltip == description, $"{name} tooltip");
        CheckResult(command.GetCanonicalName(out Guid canonical));
        Check(canonical == id, $"{name} command identity");
        CheckResult(command.GetFlags(out uint flags));
        Check(flags == 0, $"{name} is a direct command without a submenu");
        CheckResult(command.GetIcon(IntPtr.Zero, out string icon));
        Check(icon.EndsWith(",-101") && File.Exists(icon[..^5]), $"{name} packaged icon resource");
        CheckResult(command.GetState(IntPtr.Zero, false, out uint emptyState));
        Check(emptyState == 2, $"{name} is hidden without a selection or an Explorer view");
        Check(command.Invoke(IntPtr.Zero, IntPtr.Zero) < 0, $"{name} rejects invocation without a target");
    }

    private static IExplorerCommand CreateCommand(IntPtr library, Guid classId)
    {
        Guid interfaceId = typeof(IExplorerCommand).GUID;
        if (library == IntPtr.Zero)
        {
            CheckResult(Native.CoCreateInstance(ref classId, IntPtr.Zero, 4, ref interfaceId, out IExplorerCommand installed));
            return installed;
        }

        var getFactory = Marshal.GetDelegateForFunctionPointer<GetClassObject>(
            NativeLibrary.GetExport(library, "DllGetClassObject"));
        Guid factoryId = typeof(IClassFactory).GUID;
        CheckResult(getFactory(ref classId, ref factoryId, out IClassFactory factory));
        try
        {
            CheckResult(factory.CreateInstance(IntPtr.Zero, ref interfaceId, out IExplorerCommand command));
            return command;
        }
        finally { Marshal.FinalReleaseComObject(factory); }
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
        CheckResult(command.GetState(selection.Items, false, out uint state));
        Check(state == expected, description);
    }

    private static void CheckResult(int result) => Marshal.ThrowExceptionForHR(result);

    private sealed class Selection : IDisposable
    {
        public IntPtr Items { get; }
        public Selection(string[] paths)
        {
            IntPtr[] pidls = new IntPtr[paths.Length];
            try
            {
                for (int index = 0; index < paths.Length; index++)
                    CheckResult(Native.SHParseDisplayName(paths[index], IntPtr.Zero, out pidls[index], 0, out _));
                CheckResult(Native.SHCreateShellItemArrayFromIDLists((uint)pidls.Length, pidls, out IntPtr items));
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
