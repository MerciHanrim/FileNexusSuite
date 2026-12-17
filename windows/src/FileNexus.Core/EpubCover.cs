namespace FileNexus.Core;

/// <summary>An image for the front of a book, in one of the formats that every e-book reader has to show.</summary>
public sealed record EpubCover(byte[] Data, string Type, string Extension)
{
    public static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".gif"];

    /// <summary>Goes by the contents, as the name of a file can be wrong.</summary>
    /// <exception cref="InvalidDataException">Not an image of a supported format.</exception>
    public static EpubCover Load(string path)
    {
        var data = File.ReadAllBytes(path);
        bool Starts(params ReadOnlySpan<byte> mark) => data.AsSpan().StartsWith(mark);
        return Starts(0xFF, 0xD8, 0xFF) ? new(data, "image/jpeg", ".jpg")
            : Starts(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A) ? new(data, "image/png", ".png")
            : Starts(0x47, 0x49, 0x46, 0x38) ? new(data, "image/gif", ".gif")
            : throw new InvalidDataException($"{Path.GetFileName(path)}: JPG, PNG, GIF");
    }
}
