using System.Collections.Generic;
using System.IO;

namespace FileSystemTraversal
{
    public class PhysicalFileSystem : IVisitorFileSystem
    {
        public bool DirectoryExists(string path)
        {
            return Directory.Exists(path);
        }

        public IEnumerable<FileSystemEntry> EnumerateEntries(string directory)
        {
            DirectoryInfo folder = new DirectoryInfo(directory);

            foreach (FileSystemInfo item in folder.EnumerateFileSystemInfos())
            {
                bool isDirectory = item is DirectoryInfo;
                bool isSymbolicLink = item.Attributes.HasFlag(FileAttributes.ReparsePoint);

                yield return new FileSystemEntry(item.FullName, isDirectory, isSymbolicLink);
            }
        }
    }
}
