using VersOne.Epub;

namespace BookReader;

public class EpubReader
{
    public static async Task<EpubBook?> LoadBookAsync(string filePath)
    {
        try
        {
            var book = await VersOne.Epub.EpubReader.ReadBookAsync(filePath);
            return book;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading EPUB: {ex.Message}");
            return null;
        }
    }

    public static string GetBookInfo(EpubBook book)
    {
        var info = $"""
            Title: {book.Title}
            Author: {book.Author}
            Description: {book.Description ?? "N/A"}
            """;
        return info;
    }

    public static List<string> GetChaptersAsync(EpubBook book)
    {
        var chapters = new List<string>();
        
        foreach (var htmlFile in book.ReadingOrder)
        {
            var content = htmlFile.Content;
            
            if (!string.IsNullOrWhiteSpace(content))
            {
                // Clean HTML tags
                var cleanContent = System.Text.RegularExpressions.Regex.Replace(content, "<.*?>", string.Empty);
                cleanContent = System.Net.WebUtility.HtmlDecode(cleanContent);
                cleanContent = System.Text.RegularExpressions.Regex.Replace(cleanContent, @"\s+", " ");
                chapters.Add(cleanContent.Trim());
            }
        }

        return chapters;
    }

    public static string GetChapterText(List<string> chapters, int chapterIndex)
    {
        if (chapterIndex >= 0 && chapterIndex < chapters.Count)
        {
            return chapters[chapterIndex];
        }
        return string.Empty;
    }
}
