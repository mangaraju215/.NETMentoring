namespace FileSystemTraversal
{
    // Stores information about one file or folder.
    public class FileSystemEntry
    {
        public string FullPath { get; private set; }
        public bool IsDirectory { get; private set; }
        public bool IsSymbolicLink { get; private set; }

        public FileSystemEntry(string fullPath, bool isDirectory, bool isSymbolicLink = false)
        {
            FullPath = fullPath;
            IsDirectory = isDirectory;
            IsSymbolicLink = isSymbolicLink;
        }
    }
}
