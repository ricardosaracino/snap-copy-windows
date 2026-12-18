using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace SnapCopy {
    // Keep the brokered file and its metadata together from preview through upload.
    internal sealed class SelectedFile<T> {

        internal T File { get; }
        internal ulong Size { get; }
        internal DateTimeOffset DateModified { get; }
        public string Name { get; }
        public string DisplaySize => FormatSize(Size);
        public string RemoveLabel => $"Remove {Name}";

        internal SelectedFile(T file, string name, ulong size, DateTimeOffset dateModified) {

            File = file;
            Name = name;
            Size = size;
            DateModified = dateModified;
        }

        // ListView also uses this as the accessible name of each item.
        public override string ToString() => $"{Name}, {DisplaySize}";

        internal static string FormatSize(double bytes) {

            if (bytes < 1024) {
                return $"{bytes:0} B";
            }

            if (bytes < 1024 * 1024) {
                return $"{bytes / 1024:0.#} KB";
            }

            return bytes < 1024 * 1024 * 1024
                ? $"{bytes / (1024 * 1024):0.#} MB"
                : $"{bytes / (1024 * 1024 * 1024):0.#} GB";
        }
    }

    internal sealed class FileSelection<T> {

        private readonly ObservableCollection<SelectedFile<T>> _files = new ObservableCollection<SelectedFile<T>>();
        private readonly HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal IReadOnlyList<SelectedFile<T>> Files => _files;
        internal int Count => _files.Count;
        internal double TotalBytes => _files.Sum(file => (double)file.Size);

        internal bool ContainsName(string name) => _names.Contains(name);

        internal bool TryAdd(SelectedFile<T> file) {

            if (!_names.Add(file.Name)) {
                return false;
            }

            // Keep equal timestamps in selection order without replacing the list under the user.
            var index = _files.Count;

            while (index > 0 && _files[index - 1].DateModified > file.DateModified) {
                index--;
            }

            _files.Insert(index, file);

            return true;
        }

        internal void Remove(SelectedFile<T> file) {

            if (_files.Remove(file)) {
                _names.Remove(file.Name);
            }
        }

        internal IReadOnlyList<SelectedFile<T>> Snapshot() => _files.ToArray();
    }
}
