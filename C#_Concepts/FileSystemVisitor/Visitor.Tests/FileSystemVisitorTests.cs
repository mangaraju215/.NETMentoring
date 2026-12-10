using FileSystemTraversal;
using Moq;
using NUnit.Framework;

namespace Visitor.Tests
{

    [TestFixture]
    public class FileSystemVisitorTests
    {
        private readonly string root = Path.GetFullPath("sample-root");
        private Mock<IVisitorFileSystem> fileSystem = null!;
        private FileSystemEntry directory = null!;
        private FileSystemEntry nestedFile = null!;
        private FileSystemEntry file = null!;

        [SetUp]
        public void SetUp()
        {
            directory = new FileSystemEntry(Path.Combine(root, "child"), true);
            nestedFile = new FileSystemEntry(Path.Combine(directory.FullPath, "nested.txt"), false);
            file = new FileSystemEntry(Path.Combine(root, "root.log"), false);
            fileSystem = new Mock<IVisitorFileSystem>(MockBehavior.Strict);
            fileSystem.Setup(fs => fs.DirectoryExists(root)).Returns(true);
            fileSystem.Setup(fs => fs.EnumerateEntries(root)).Returns(new[] { directory, file });
            fileSystem.Setup(fs => fs.EnumerateEntries(directory.FullPath)).Returns(new[] { nestedFile });
        }

        // Uses the mock folder tree from SetUp.
        private FileSystemVisitor Create(Predicate<FileSystemEntry>? filter = null)
        {
            if (filter == null)
            {
                filter = entry => true;
            }

            return new FileSystemVisitor(root, filter, fileSystem.Object);
        }

        private static void Subscribe(
            FileSystemVisitor visitor, string eventName, EventHandler<EntryFoundEventArgs> handler)
        {
            switch (eventName)
            {
                case "FileFound":
        visitor.FileFound += handler;
        break;
                case "DirectoryFound":
        visitor.DirectoryFound += handler;
        break;
                case "FilteredFileFound":
        visitor.FilteredFileFound += handler;
        break;
                case "FilteredDirectoryFound":
        visitor.FilteredDirectoryFound += handler;
        break;
                default:
        throw new ArgumentException("Unknown event.", nameof(eventName));
            }
        }

        [Test]
        public void Visit_ReturnsDepthFirstLinearSequence()
        {
            Assert.That(Create().Visit(), Is.EqualTo(new[] { directory, nestedFile, file }));
        }

        [Test]
        public void Visit_IsLazy_AndDoesNotReadAhead()
        {
            FileSystemVisitor visitor = Create();
            IEnumerable<FileSystemEntry> sequence = visitor.Visit();
            fileSystem.Verify(fs => fs.DirectoryExists(It.IsAny<string>()), Times.Never);
            using (IEnumerator<FileSystemEntry> iterator = sequence.GetEnumerator())
            {
                Assert.That(iterator.MoveNext(), Is.True);
                Assert.That(iterator.Current, Is.EqualTo(directory));
                fileSystem.Verify(fs => fs.EnumerateEntries(directory.FullPath), Times.Never);
            }
        }

        [Test]
        public void Visit_FilteredDirectoryStillHasItsChildrenSearched()
        {
            Assert.That(Create(entry => !entry.IsDirectory).Visit(),
                Is.EqualTo(new[] { nestedFile, file }));
        }

        [Test]
        public void Visit_RejectAll_ReturnsEmpty()
        {
            Assert.That(Create(_ => false).Visit(), Is.Empty);
        }

        [Test]
        public void Visit_EventsOccurInOrderBeforeAndAfterFiltering()
        {
            List<string> events = new List<string>();
            FileSystemVisitor visitor = Create(entry =>
            {
                events.Add("filter:" + Path.GetFileName(entry.FullPath));
                return entry.IsDirectory;
            });
            visitor.SearchStarted += (sender, e) => events.Add("start");
            visitor.SearchFinished += (sender, e) => events.Add("finish");
            visitor.DirectoryFound += (sender, e) => events.Add("directory:" + Path.GetFileName(e.Entry.FullPath));
            visitor.FileFound += (sender, e) => events.Add("file:" + Path.GetFileName(e.Entry.FullPath));
            visitor.FilteredDirectoryFound += (sender, e) => events.Add("filtered-directory");
            visitor.FilteredFileFound += (sender, e) => events.Add("filtered-file");

            visitor.Visit().ToArray();

            Assert.That(events, Is.EqualTo(new[]
            {
                "start", "directory:child", "filter:child", "filtered-directory",
                "file:nested.txt", "filter:nested.txt", "file:root.log", "filter:root.log", "finish"
            }));
        }

        [TestCase("FileFound")]
        [TestCase("DirectoryFound")]
        [TestCase("FilteredFileFound")]
        [TestCase("FilteredDirectoryFound")]
        public void Visit_EachFoundEventCanExcludeAnEntry(string eventName)
        {
            FileSystemVisitor visitor = Create();
            FileSystemEntry? excluded = null;
            Subscribe(visitor, eventName, (sender, e) =>
            {
                if (excluded == null)
                {
                    excluded = e.Entry;
                    e.Exclude = true;
                }
            });

            FileSystemEntry[] result = visitor.Visit().ToArray();

            Assert.That(excluded, Is.Not.Null);
            Assert.That(result, Does.Not.Contain(excluded));
            Assert.That(result.Length, Is.EqualTo(2));
            if (eventName.Contains("Directory"))
            {
                Assert.That(result, Does.Contain(nestedFile));
            }
        }

        [TestCase("FileFound", 1)]
        [TestCase("DirectoryFound", 0)]
        [TestCase("FilteredFileFound", 1)]
        [TestCase("FilteredDirectoryFound", 0)]
        public void Visit_EachFoundEventCanAbortImmediately(string eventName, int expectedCount)
        {
            FileSystemVisitor visitor = Create();
            int finished = 0;
            visitor.SearchFinished += (sender, e) => finished++;
            Subscribe(visitor, eventName, (sender, e) => e.AbortSearch = true);

            Assert.That(visitor.Visit().Count(), Is.EqualTo(expectedCount));
            Assert.That(finished, Is.EqualTo(1));
            if (expectedCount == 0)
            {
                fileSystem.Verify(fs => fs.EnumerateEntries(directory.FullPath), Times.Never);
            }
        }

        [Test]
        public void Visit_PreFilterExclusionCannotBeUndoneByFilteredEvent()
        {
            FileSystemVisitor visitor = Create();
            visitor.DirectoryFound += (sender, e) => e.Exclude = true;
            visitor.FilteredDirectoryFound += (sender, e) => e.Exclude = false;
            Assert.That(visitor.Visit(), Is.EqualTo(new[] { nestedFile, file }));
        }

        [Test]
        public void Visit_EmptyDirectory_RaisesStartAndFinish()
        {
            fileSystem.Setup(fs => fs.EnumerateEntries(root)).Returns(Array.Empty<FileSystemEntry>());
            List<string> stages = new List<string>();
            FileSystemVisitor visitor = Create();
            visitor.SearchStarted += (sender, e) => stages.Add("start");
            visitor.SearchFinished += (sender, e) => stages.Add("finish");

            Assert.That(visitor.Visit(), Is.Empty);
            Assert.That(stages, Is.EqualTo(new[] { "start", "finish" }));
        }

        [Test]
        public void Visit_DisposedEarly_RaisesFinish()
        {
            int finished = 0;
            FileSystemVisitor visitor = Create();
            visitor.SearchFinished += (sender, e) => finished++;
            using (IEnumerator<FileSystemEntry> iterator = visitor.Visit().GetEnumerator())
            {
                Assert.That(iterator.MoveNext(), Is.True);
                Assert.That(finished, Is.Zero);
            }
            Assert.That(finished, Is.EqualTo(1));
        }

        [Test]
        public void Visit_MissingRoot_ThrowsAndRaisesFinish()
        {
            fileSystem.Setup(fs => fs.DirectoryExists(root)).Returns(false);
            FileSystemVisitor visitor = Create();
            int finished = 0;
            visitor.SearchFinished += (sender, e) => finished++;

            Assert.Throws<DirectoryNotFoundException>(() => visitor.Visit().ToArray());
            Assert.That(finished, Is.EqualTo(1));
        }

        [Test]
        public void Visit_AccessDenied_PropagatesAndRaisesFinish()
        {
            fileSystem.Setup(fs => fs.EnumerateEntries(directory.FullPath))
                .Throws<UnauthorizedAccessException>();
            FileSystemVisitor visitor = Create();
            int finished = 0;
            visitor.SearchFinished += (sender, e) => finished++;

            Assert.Throws<UnauthorizedAccessException>(() => visitor.Visit().ToArray());
            Assert.That(finished, Is.EqualTo(1));
        }

        [Test]
        public void Visit_ThrowingFilter_RaisesFinish()
        {
            FileSystemVisitor visitor = Create(_ => throw new InvalidOperationException("Filter failed"));
            int finished = 0;
            visitor.SearchFinished += (sender, e) => finished++;
            Assert.Throws<InvalidOperationException>(() => visitor.Visit().ToArray());
            Assert.That(finished, Is.EqualTo(1));
        }

        [Test]
        public void Visit_SymbolicLink_IsReportedWithoutRecursing()
        {
            FileSystemEntry link = new FileSystemEntry(Path.Combine(root, "link"), true, true);
            fileSystem.Setup(fs => fs.EnumerateEntries(root)).Returns(new[] { link });
            Assert.That(Create().Visit(), Is.EqualTo(new[] { link }));
            fileSystem.Verify(fs => fs.EnumerateEntries(link.FullPath), Times.Never);
        }

        [Test]
        public void Visit_CanBeEnumeratedAgainAfterAbort()
        {
            FileSystemVisitor visitor = Create();
            EventHandler<EntryFoundEventArgs> abort = (sender, e) => e.AbortSearch = true;
            visitor.DirectoryFound += abort;
            Assert.That(visitor.Visit(), Is.Empty);
            visitor.DirectoryFound -= abort;
            Assert.That(visitor.Visit().Count(), Is.EqualTo(3));
        }

        [Test]
        public void Constructor_RejectsInvalidArguments()
        {
            Assert.Throws<ArgumentNullException>(() => new FileSystemVisitor(null!));
            Assert.Throws<ArgumentException>(() => new FileSystemVisitor(" "));
            Assert.Throws<ArgumentNullException>(() => new FileSystemVisitor(root, null!));
            Assert.Throws<ArgumentNullException>(() => new FileSystemVisitor(root, _ => true, null!));
        }
    }

}
