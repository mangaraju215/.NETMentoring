using System;
using System.Collections.Generic;
using System.IO;

namespace FileSystemTraversal
{
    public class FileSystemVisitor
    {
        private readonly string rootDirectory;
        private readonly Predicate<FileSystemEntry> filter;
        private readonly IVisitorFileSystem fileSystem;

        public event EventHandler? SearchStarted;
        public event EventHandler? SearchFinished;
        public event EventHandler<EntryFoundEventArgs>? FileFound;
        public event EventHandler<EntryFoundEventArgs>? DirectoryFound;
        public event EventHandler<EntryFoundEventArgs>? FilteredFileFound;
        public event EventHandler<EntryFoundEventArgs>? FilteredDirectoryFound;

        // The default filter accepts every file and folder.
        public FileSystemVisitor(string rootDirectory)
            : this(rootDirectory, AcceptAll)
        {
        }

        public FileSystemVisitor(string rootDirectory, Predicate<FileSystemEntry> filter)
            : this(rootDirectory, filter, new PhysicalFileSystem())
        {
        }

        // This constructor also allows tests to supply a mocked filesystem.
        public FileSystemVisitor(string rootDirectory, Predicate<FileSystemEntry> filter,
            IVisitorFileSystem fileSystem)
        {
            if (rootDirectory == null)
            {
                throw new ArgumentNullException(nameof(rootDirectory));
            }

            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("Enter a folder path.", nameof(rootDirectory));
            }

            if (filter == null)
            {
                throw new ArgumentNullException(nameof(filter));
            }

            if (fileSystem == null)
            {
                throw new ArgumentNullException(nameof(fileSystem));
            }

            this.rootDirectory = Path.GetFullPath(rootDirectory);
            this.filter = filter;
            this.fileSystem = fileSystem;
        }

        private static bool AcceptAll(FileSystemEntry entry)
        {
            return true;
        }

        public IEnumerable<FileSystemEntry> Visit()
        {
            // Each enumeration has its own stop flag.
            SearchState state = new SearchState();

            try
            {
                SearchStarted?.Invoke(this, EventArgs.Empty);

                if (!fileSystem.DirectoryExists(rootDirectory))
                {
                    throw new DirectoryNotFoundException("Directory does not exist: " + rootDirectory);
                }

                foreach (FileSystemEntry entry in SearchDirectory(rootDirectory, state))
                {
                    yield return entry;
                }
            }
            finally
            {
                // Also runs after an abort, an error, or disposal of the iterator.
                SearchFinished?.Invoke(this, EventArgs.Empty);
            }
        }

        private IEnumerable<FileSystemEntry> SearchDirectory(string directory, SearchState state)
        {
            foreach (FileSystemEntry entry in fileSystem.EnumerateEntries(directory))
            {
                EntryFoundEventArgs found = new EntryFoundEventArgs(entry);

                if (entry.IsDirectory)
                {
                    DirectoryFound?.Invoke(this, found);
                }
                else
                {
                    FileFound?.Invoke(this, found);
                }

                if (found.AbortSearch)
                {
                    state.AbortSearch = true;
                    yield break;
                }

                // The delegate decides whether this entry matches the filter.
                if (filter(entry))
                {
                    EntryFoundEventArgs filtered = new EntryFoundEventArgs(entry);
                    filtered.Exclude = found.Exclude;

                    if (entry.IsDirectory)
                    {
                        FilteredDirectoryFound?.Invoke(this, filtered);
                    }
                    else
                    {
                        FilteredFileFound?.Invoke(this, filtered);
                    }

                    if (filtered.AbortSearch)
                    {
                        state.AbortSearch = true;
                        yield break;
                    }

                    if (!found.Exclude && !filtered.Exclude)
                    {
                        // Returns one result, then pauses until the next result is requested.
                        yield return entry;
                    }
                }

                // Search children even if their parent folder was filtered out or excluded.
                // Skip links to prevent repeatedly visiting the same folders.
                if (entry.IsDirectory && !entry.IsSymbolicLink)
                {
                    foreach (FileSystemEntry child in SearchDirectory(entry.FullPath, state))
                    {
                        yield return child;
                    }

                    if (state.AbortSearch)
                    {
                        yield break;
                    }
                }
            }
        }

        // Shared by recursive calls so a stop request also stops the parent folders.
        private class SearchState
        {
            public bool AbortSearch { get; set; }
        }
    }
}
