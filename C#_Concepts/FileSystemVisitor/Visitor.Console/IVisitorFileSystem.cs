using System.Collections.Generic;

namespace FileSystemTraversal
{
    // Tests can provide a mock implementation instead of reading real folders.
    public interface IVisitorFileSystem
    {
        bool DirectoryExists(string path);
        IEnumerable<FileSystemEntry> EnumerateEntries(string directory);
    }
}
