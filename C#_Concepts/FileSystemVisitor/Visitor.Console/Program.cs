using System;
using System.IO;

namespace FileSystemTraversal
{
    internal class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length < 1 || args.Length > 2)
            {
                Console.Error.WriteLine("Usage: Visitor.Console <folder> [name-contains]");
                return 1;
            }

            try
            {
                FileSystemVisitor visitor;

                if (args.Length == 2)
                {
                    string searchText = args[1];

                    // This lambda is the filtering algorithm passed to the constructor.
                    visitor = new FileSystemVisitor(args[0], entry =>
                        Path.GetFileName(entry.FullPath).Contains(
                            searchText, StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    visitor = new FileSystemVisitor(args[0]);
                }

                visitor.SearchStarted += ShowSearchStarted;
                visitor.SearchFinished += ShowSearchFinished;

                foreach (FileSystemEntry entry in visitor.Visit())
                {
                    if (entry.IsDirectory)
                    {
                        Console.WriteLine("[Directory] " + entry.FullPath);
                    }
                    else
                    {
                        Console.WriteLine("[File] " + entry.FullPath);
                    }
                }

                return 0;
            }
            catch (IOException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
            catch (UnauthorizedAccessException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
            catch (ArgumentException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
            catch (NotSupportedException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static void ShowSearchStarted(object? sender, EventArgs e)
        {
            Console.Error.WriteLine("Search started.");
        }

        private static void ShowSearchFinished(object? sender, EventArgs e)
        {
            Console.Error.WriteLine("Search finished.");
        }
    }
}
