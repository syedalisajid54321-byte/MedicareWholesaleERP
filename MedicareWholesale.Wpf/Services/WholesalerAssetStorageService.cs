using System;
using System.IO;
using System.Linq;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Stores wholesaler branding assets (logo/signature) in a safe ProgramData location.
    /// Stores relative paths in the database; never stores binary image blobs in SQL.
    /// </summary>
    public class WholesalerAssetStorageService
    {
        private static readonly string[] AllowedExtensions = [".png", ".jpg", ".jpeg", ".bmp"];
        private const long MaxFileSizeBytes = 10 * 1024 * 1024;

        public string GetAssetRootPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "MedicareWholesale",
                "Assets");
        }

        public string StoreAsset(string sourceFilePath, string assetKind)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath))
            {
                throw new ArgumentException("Please select an image file.", nameof(sourceFilePath));
            }

            if (string.IsNullOrWhiteSpace(assetKind))
            {
                throw new ArgumentException("Asset type is required.", nameof(assetKind));
            }

            string fullSourcePath = Path.GetFullPath(sourceFilePath);

            if (!File.Exists(fullSourcePath))
            {
                throw new FileNotFoundException("The selected image file was not found.", fullSourcePath);
            }

            string extension = Path.GetExtension(fullSourcePath).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
            {
                throw new InvalidOperationException("Unsupported image format. Please select a PNG, JPG, JPEG, or BMP file.");
            }

            var fileInfo = new FileInfo(fullSourcePath);
            if (fileInfo.Length <= 0 || fileInfo.Length > MaxFileSizeBytes)
            {
                throw new InvalidOperationException("The selected image must be greater than 0 bytes and no larger than 10 MB.");
            }

            string normalizedKind = NormalizeAssetKind(assetKind);
            string assetRoot = GetAssetRootPath();

            try
            {
                Directory.CreateDirectory(assetRoot);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "The wholesaler asset folder could not be created. Please ensure the application can write to ProgramData.",
                    ex);
            }

            string relativePath;
            string destinationPath;
            do
            {
                string fileName = $"{normalizedKind}_{DateTime.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}{extension}";
                relativePath = Path.Combine("Assets", fileName);
                destinationPath = Path.Combine(assetRoot, fileName);
            }
            while (File.Exists(destinationPath));

            try
            {
                using FileStream source = new(fullSourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using FileStream destination = new(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                source.CopyTo(destination);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new InvalidOperationException(
                    "The application does not have permission to save the selected image to the asset folder.",
                    ex);
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException("The selected image could not be saved to the asset folder.", ex);
            }

            // Store only a relative path in the database.
            return relativePath;
        }

        public string? ResolveAssetPath(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return null;
            }

            string trimmed = relativePath.Trim().Replace('/', Path.DirectorySeparatorChar);

            if (Path.IsPathRooted(trimmed))
            {
                throw new InvalidOperationException("Stored asset paths must be relative to the application asset root.");
            }

            string assetRoot = Path.GetFullPath(GetAssetRootPath());
            string rootWithSeparator = assetRoot.EndsWith(Path.DirectorySeparatorChar)
                ? assetRoot
                : assetRoot + Path.DirectorySeparatorChar;
            string baseDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "MedicareWholesale");

            string candidate = trimmed;
            if (trimmed.StartsWith("Assets" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                candidate = Path.GetFileName(trimmed);
            }

            // Reject traversal and enforce that the resolved path remains inside the asset root.
            if (candidate.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(candidate) || candidate != Path.GetFileName(candidate))
            {
                throw new InvalidOperationException("The stored asset path is invalid.");
            }

            string fullPath = Path.GetFullPath(Path.Combine(assetRoot, candidate));
            if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The stored asset path is outside the approved asset folder.");
            }

            // Ensure the base directory is the expected ProgramData application root.
            string expectedBase = Path.GetFullPath(baseDirectory);
            if (!assetRoot.StartsWith(expectedBase, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The asset folder configuration is invalid.");
            }

            return fullPath;
        }

        private static string NormalizeAssetKind(string assetKind)
        {
            string normalized = new(assetKind.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            return string.IsNullOrWhiteSpace(normalized) ? "asset" : normalized;
        }
    }
}
