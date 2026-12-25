using JellyfinReelReciever.Intro;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using NUnit.Framework;

namespace JellyfinReelReciever.Tests;

/// <summary>
/// Regressietest voor het zwarte-scherm-probleem: zonder eigen poster toont Jellyfin niets
/// terwijl het wachtscherm nog laadt. De nep-introvideo moet de poster van de echte film
/// overnemen, zodat de gebruiker meteen iets ziet in plaats van een zwart scherm.
/// </summary>
public sealed class PosterOverdrachtTests
{
    // BaseItem.SetImagePath/GetImagePath lezen hun bestandsinfo via dit statische, door
    // Jellyfin normaal bij opstart ingestelde, servicepunt. Buiten de echte server (zoals
    // hier) staat het op null; zet een minimale, voor deze test toereikende invulling.
    private sealed class MinimaalBestandssysteem : IFileSystem
    {
        public FileSystemMetadata GetFileInfo(string path) => new()
        {
            FullName = path,
            Name = Path.GetFileName(path),
            Exists = File.Exists(path),
            Length = File.Exists(path) ? new FileInfo(path).Length : 0,
        };

        public bool FileExists(string path) => File.Exists(path);

        // Verder niets van deze interface is nodig voor SetImagePath/GetImagePath.
        public bool IsShortcut(string filename) => throw new NotImplementedException();
        public string ResolveShortcut(string shortcutPath) => throw new NotImplementedException();
        public void CreateShortcut(string shortcutPath, string target) => throw new NotImplementedException();
        public string MakeAbsolutePath(string folderPath, string filePath) => throw new NotImplementedException();
        public void MoveDirectory(string source, string target) => throw new NotImplementedException();
        public FileSystemMetadata GetFileSystemInfo(string path) => throw new NotImplementedException();
        public FileSystemMetadata GetDirectoryInfo(string path) => throw new NotImplementedException();
        public string GetValidFilename(string filename) => throw new NotImplementedException();
        public DateTime GetCreationTimeUtc(FileSystemMetadata info) => throw new NotImplementedException();
        public DateTime GetCreationTimeUtc(string path) => throw new NotImplementedException();
        public DateTime GetLastWriteTimeUtc(FileSystemMetadata info) => info.LastWriteTimeUtc;
        public DateTime GetLastWriteTimeUtc(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
        public void SwapFiles(string file1, string file2) => throw new NotImplementedException();
        public bool AreEqual(string path1, string path2) => throw new NotImplementedException();
        public bool ContainsSubPath(string parentPath, string path) => throw new NotImplementedException();
        public string GetFileNameWithoutExtension(FileSystemMetadata info) => throw new NotImplementedException();
        public bool IsPathFile(string path) => throw new NotImplementedException();
        public void DeleteFile(string path) => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetDirectories(string path, bool recursive = false) => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetFiles(string path, bool recursive = false) => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetFiles(string path, string searchPattern, bool recursive) => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetFiles(string path, string[]? searchPatterns = null, bool recursive = false, bool caseSensitiveSearch = false)
            => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetFiles(string path, IReadOnlyList<string>? extensions, bool enableCaseSensitiveExtensions, bool recursive)
            => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetFiles(string path, string searchPattern, IReadOnlyList<string>? extensions, bool enableCaseSensitiveExtensions, bool recursive)
            => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetFileSystemEntries(string path, bool recursive = false) => throw new NotImplementedException();
        public IEnumerable<string> GetDirectoryPaths(string path, bool recursive = false) => throw new NotImplementedException();
        public IEnumerable<string> GetFilePaths(string path, bool recursive = false) => throw new NotImplementedException();
        public IEnumerable<string> GetFilePaths(string path, string[]? extensions, bool enableCaseSensitiveExtensions, bool recursive) => throw new NotImplementedException();
        public IEnumerable<string> GetFileSystemEntryPaths(string path, bool recursive = false) => throw new NotImplementedException();
        public void SetHidden(string path, bool hidden) => throw new NotImplementedException();
        public void SetAttributes(string path, bool readOnly, bool hidden) => throw new NotImplementedException();
        public IEnumerable<FileSystemMetadata> GetDrives() => throw new NotImplementedException();
        public bool DirectoryExists(string path) => throw new NotImplementedException();
    }

    [OneTimeSetUp]
    public void ZetBestandssysteem() => BaseItem.FileSystem = new MinimaalBestandssysteem();

    [Test]
    public void KopieertDePosterVanDeFilmNaarDeIntro()
    {
        var posterPad = Path.GetTempFileName();
        try
        {
            var film = new Movie();
            film.SetImagePath(ImageType.Primary, posterPad);
            var intro = new Video();

            PosterOverdracht.Kopieer(film, intro);

            Assert.That(intro.GetImagePath(ImageType.Primary, 0), Is.EqualTo(posterPad));
        }
        finally { File.Delete(posterPad); }
    }

    [Test]
    public void LaatDeIntroZonderPosterAlsDeFilmErZelfGeenHeeft()
    {
        var film = new Movie();
        var intro = new Video();

        PosterOverdracht.Kopieer(film, intro);

        Assert.That(intro.GetImagePath(ImageType.Primary, 0), Is.Null);
    }

    [Test]
    public void SlaatEenNietBestaandPosterbestandOver()
    {
        var film = new Movie();
        film.SetImagePath(ImageType.Primary, Path.Combine(Path.GetTempPath(), "bestaat-niet-" + Guid.NewGuid().ToString("N") + ".jpg"));
        var intro = new Video();

        PosterOverdracht.Kopieer(film, intro);

        Assert.That(intro.GetImagePath(ImageType.Primary, 0), Is.Null);
    }
}
