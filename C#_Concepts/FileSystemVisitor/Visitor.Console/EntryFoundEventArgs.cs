using System;

namespace FileSystemTraversal
{
    // Event handlers set these flags to control the search.
    public class EntryFoundEventArgs : EventArgs
    {
        public FileSystemEntry Entry { get; private set; }
        public bool AbortSearch { get; set; }
        public bool Exclude { get; set; }

        public EntryFoundEventArgs(FileSystemEntry entry)
        {
            Entry = entry;
        }
    }
}
