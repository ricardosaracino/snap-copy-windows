using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

namespace SnapCopy {
    // A row starts with burn off. Only explicit user actions change the policy.
    internal abstract partial class BurnOption : INotifyPropertyChanged {

        private bool _burn;
        public string Name { get; protected set; }
        public bool Burn {
            get => _burn;
            internal set {

                if (_burn == value) {
                    return;
                }

                _burn = value;
                Changed();
            }
        }

        public string BurnLabel => $"{(Burn ? "Turn off burn" : "Burn after download")} for {Name}";
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    // Keep the brokered file and its metadata together from preview through upload.
    internal sealed partial class SelectedFile<T> : BurnOption {

        internal T File { get; }
        internal ulong Size { get; }
        internal DateTimeOffset DateModified { get; }
        public string DisplaySize => FormatSize(Size);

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
        private readonly Dictionary<string, SelectedFile<T>> _names =
            new Dictionary<string, SelectedFile<T>>(StringComparer.OrdinalIgnoreCase);

        // Keep the byte count exact even after removing a very large file.
        private decimal _totalBytes;

        internal IReadOnlyList<SelectedFile<T>> Files => _files;
        internal int Count => _files.Count;
        internal double TotalBytes => (double)_totalBytes;

        internal bool ContainsName(string name) => _names.ContainsKey(name);

        internal bool Contains(SelectedFile<T> file) => _names.TryGetValue(file.Name, out var selected) && selected == file;

        internal bool TryAdd(SelectedFile<T> file) {

            if (ContainsName(file.Name)) {
                return false;
            }

            // Append ordered batches directly. Otherwise insert after all equal timestamps.
            var index = _files.Count;

            if (index > 0 && _files[index - 1].DateModified > file.DateModified) {
                var low = 0;

                while (low < index) {
                    var middle = low + (index - low) / 2;

                    if (_files[middle].DateModified <= file.DateModified) {
                        low = middle + 1;
                    } else {
                        index = middle;
                    }
                }
            }

            _names.Add(file.Name, file);
            _totalBytes += file.Size;
            _files.Insert(index, file);

            return true;
        }

        internal void Remove(SelectedFile<T> file) {

            var index = _files.IndexOf(file);

            if (index < 0) {
                return;
            }

            _totalBytes -= file.Size;
            _names.Remove(file.Name);
            _files.RemoveAt(index);
        }

        internal void Clear() {

            _names.Clear();
            _totalBytes = 0;
            _files.Clear();
        }

        internal IReadOnlyList<SelectedFile<T>> Snapshot() => _files.ToArray();
    }
}
