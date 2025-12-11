using BookReader;
using EpubBook = VersOne.Epub.EpubBook;
using System.Text.Json;

Console.WriteLine("=== Book Reader with Local LLM ===\n");

// Load configuration
var configPath = "config.json";
string modelsDirectory = "../models/";
string booksDirectory = "books/";

if (File.Exists(configPath))
{
    try
    {
        var configJson = await File.ReadAllTextAsync(configPath);
        var config = JsonSerializer.Deserialize<JsonElement>(configJson);
        
        if (config.TryGetProperty("modelsDirectory", out var modelsDirProp))
            modelsDirectory = modelsDirProp.GetString() ?? modelsDirectory;
        
        if (config.TryGetProperty("booksDirectory", out var booksDirProp))
            booksDirectory = booksDirProp.GetString() ?? booksDirectory;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Warning: Could not load config.json: {ex.Message}");
        Console.WriteLine("Using default directories.\n");
    }
}

string? selectedModel = null;

// Check for available models
Console.WriteLine("Looking for models in: " + Path.GetFullPath(modelsDirectory));
if (!Directory.Exists(modelsDirectory))
{
    Directory.CreateDirectory(modelsDirectory);
    Console.WriteLine("\nNo models directory found. Created '../models/' directory.");
    Console.WriteLine("\nTo get started, download a model:");
    Console.WriteLine("  - Llama 3.2 3B: https://huggingface.co/meta-llama/Llama-3.2-3B-Instruct-GGUF");
    Console.WriteLine("  - Llama 3.2 1B: https://huggingface.co/meta-llama/Llama-3.2-1B-Instruct-GGUF");
    Console.WriteLine("\nPlace the GGUF files in the '../models/' directory and run again.");
    return;
}

var ggufFiles = Directory.GetFiles(modelsDirectory, "*.gguf");
if (ggufFiles.Length == 0)
{
    Console.WriteLine("\nNo GGUF model files found in '../models/' directory.");
    Console.WriteLine("\nDownload models from:");
    Console.WriteLine("  - Llama 3.2 3B: https://huggingface.co/meta-llama/Llama-3.2-3B-Instruct-GGUF");
    Console.WriteLine("  - Llama 3.2 1B: https://huggingface.co/meta-llama/Llama-3.2-1B-Instruct-GGUF");
    return;
}

// Display available models
Console.WriteLine($"\nFound {ggufFiles.Length} model(s):");
for (int i = 0; i < ggufFiles.Length; i++)
{
    Console.WriteLine($"  [{i + 1}] {Path.GetFileName(ggufFiles[i])}");
}

// Select model
if (ggufFiles.Length == 1)
{
    selectedModel = ggufFiles[0];
    Console.WriteLine($"\nUsing model: {Path.GetFileName(selectedModel)}");
}
else
{
    Console.Write("\nSelect model number: ");
    if (int.TryParse(Console.ReadLine(), out int choice) && choice > 0 && choice <= ggufFiles.Length)
    {
        selectedModel = ggufFiles[choice - 1];
        Console.WriteLine($"Selected: {Path.GetFileName(selectedModel)}");
    }
    else
    {
        Console.WriteLine("Invalid selection.");
        return;
    }
}

// Context size selection
Console.WriteLine("\n=== Select Context Size ===");
Console.WriteLine("1. 32K tokens");
Console.WriteLine("2. 64K tokens (Default)");
Console.WriteLine("3. 128K tokens");
Console.WriteLine("4. 256K tokens");
Console.WriteLine("5. 512K tokens");
Console.Write("\nSelect context size [2]: ");
var contextInput = Console.ReadLine();
uint contextSize = 65536; // Default 64K

if (!string.IsNullOrWhiteSpace(contextInput))
{
    contextSize = contextInput switch
    {
        "1" => 32768,
        "2" => 65536,
        "3" => 131072,
        "4" => 262144,
        "5" => 524288,
        _ => 131072
    };
}

Console.WriteLine($"Selected context size: {contextSize / 1024}K tokens\n");

// Book selection
string? selectedBook = null;

Console.WriteLine("\nLooking for books in: " + Path.GetFullPath(booksDirectory));
if (!Directory.Exists(booksDirectory))
{
    Directory.CreateDirectory(booksDirectory);
    Console.WriteLine("\nNo books directory found. Created './books/' directory.");
    Console.WriteLine("\nPlace EPUB files in the './books/' directory and run again.");
    return;
}

var epubFiles = Directory.GetFiles(booksDirectory, "*.epub");
if (epubFiles.Length == 0)
{
    Console.WriteLine("\nNo EPUB files found in './books/' directory.");
    Console.WriteLine("\nPlace EPUB files in the './books/' directory and run again.");
    return;
}

// Display available books
Console.WriteLine($"\nFound {epubFiles.Length} book(s):");
for (int i = 0; i < epubFiles.Length; i++)
{
    Console.WriteLine($"  [{i + 1}] {Path.GetFileName(epubFiles[i])}");
}

// Select book
if (epubFiles.Length == 1)
{
    selectedBook = epubFiles[0];
    Console.WriteLine($"\nUsing book: {Path.GetFileName(selectedBook)}");
}
else
{
    Console.Write("\nSelect book number: ");
    if (int.TryParse(Console.ReadLine(), out int choice) && choice > 0 && choice <= epubFiles.Length)
    {
        selectedBook = epubFiles[choice - 1];
        Console.WriteLine($"Selected: {Path.GetFileName(selectedBook)}");
    }
    else
    {
        Console.WriteLine("Invalid selection.");
        return;
    }
}

// Load book
Console.WriteLine("\nLoading book...");
var book = await BookReader.EpubReader.LoadBookAsync(selectedBook);
if (book == null)
{
    Console.WriteLine("Failed to load book.");
    return;
}

Console.WriteLine("\nBook Information:");
Console.WriteLine(BookReader.EpubReader.GetBookInfo(book));

Console.WriteLine("\nExtracting chapters...");
var chapterTexts = BookReader.EpubReader.GetChaptersAsync(book);
var chapters = chapterTexts.Select((text, index) => new Chapter(index + 1, text)).ToList();
Console.WriteLine($"Found {chapters.Count} chapters/sections.\n");

// Setup cache directory
var bookFileName = Path.GetFileNameWithoutExtension(selectedBook);
var modelFileName = Path.GetFileNameWithoutExtension(selectedModel);
var cacheDirectory = Path.Combine("cache", bookFileName, modelFileName);
Directory.CreateDirectory(cacheDirectory);

// Setup logs directory
var logsDirectory = Path.Combine("logs", bookFileName, modelFileName);
Directory.CreateDirectory(logsDirectory);

// Initialize LLM
Console.WriteLine("Loading language model (this may take a moment)...");
using var llama = new LlamaService(selectedModel, logsDirectory, contextSize);
Console.WriteLine("Model loaded successfully!\n");

// Main menu loop
bool running = true;
while (running)
{
    Console.WriteLine("\n=== Main Menu ===");
    Console.WriteLine("1. Summarize a specific chapter");
    Console.WriteLine("2. Summarize the entire book");
    Console.WriteLine("3. Ask a question about a chapter");
    Console.WriteLine("4. Ask a question about the entire book");
    Console.WriteLine("5. List chapters");
    Console.WriteLine("6. Exit");
    Console.Write("\nSelect an option: ");
    
    var choice = Console.ReadLine();
    
    switch (choice)
    {
        case "1":
            await SummarizeChapter(llama, chapters, cacheDirectory);
            break;
        case "2":
            await SummarizeBook(llama, chapters, book.Title, cacheDirectory);
            break;
        case "3":
            await AskChapterQuestion(llama, chapters, cacheDirectory);
            break;
        case "4":
            await AskBookQuestion(llama, chapters, book.Title, cacheDirectory);
            break;
        case "5":
            ListChapters(chapters);
            break;
        case "6":
            running = false;
            Console.WriteLine("\nGoodbye!");
            break;
        default:
            Console.WriteLine("Invalid option. Please try again.");
            break;
    }
}

// === Helper Functions ===

static async Task<List<string>> GetOrGenerateChapterSummaries(LlamaService llama, List<Chapter> chapters, string cacheDirectory)
{
    var chapterSummaries = new List<string>();
    
    for (int i = 0; i < chapters.Count; i++)
    {
        var chapter = chapters[i];
        var cacheFile = Path.Combine(cacheDirectory, $"chapter_{chapter.Number}_summary.txt");
        string summary;
        
        if (File.Exists(cacheFile))
        {
            Console.WriteLine($"Loading cached summary for chapter {chapter.Number}/{chapters[^1].Number}...");
            summary = await File.ReadAllTextAsync(cacheFile);
        }
        else
        {
            Console.WriteLine($"Generating summary for chapter {chapter.Number}/{chapters[^1].Number} ({chapter.Text.Length} characters)...");
            summary = await llama.SummarizeTextAsync(chapter.Text, "a chapter of a book", maxTokens: 500);
            await File.WriteAllTextAsync(cacheFile, summary);
        }
        
        chapterSummaries.Add($"Chapter {chapter.Number}: {summary}");
    }
    
    return chapterSummaries;
}

static async Task SummarizeChapter(LlamaService llama, List<Chapter> chapters, string cacheDirectory)
{
    Console.Write($"\nEnter chapter number (1-{chapters.Count}): ");
    if (int.TryParse(Console.ReadLine(), out int chapterNum) && chapterNum >= 1 && chapterNum <= chapters.Count)
    {
        var chapter = chapters.FirstOrDefault(c => c.Number == chapterNum);
        if (chapter == null)
        {
            Console.WriteLine("Chapter not found.");
            return;
        }
        
        Console.WriteLine();
        var summaries = await GetOrGenerateChapterSummaries(llama, new List<Chapter> { chapter }, cacheDirectory);
        
        if (summaries.Count > 0)
        {
            Console.WriteLine("\n=== Summary ===");
            // Remove the "Chapter X: " prefix since we already know which chapter it is
            var summary = summaries[0].Substring(summaries[0].IndexOf(": ") + 2);
            Console.WriteLine(summary);
        }
    }
    else
    {
        Console.WriteLine("Invalid chapter number.");
    }
}

static async Task SummarizeBook(LlamaService llama, List<Chapter> chapters, string bookTitle, string cacheDirectory)
{
    Console.WriteLine("\nSummarizing the entire book (this may take a while)...");
    Console.WriteLine("Processing all chapters individually first...\n");
    
    var chapterSummaries = await GetOrGenerateChapterSummaries(llama, chapters, cacheDirectory);
    
    // Create overall summary from chapter summaries
    Console.WriteLine("\nCreating overall book summary from all chapter summaries...\n");
    var combinedSummaries = string.Join("\n\n", chapterSummaries);
    
    var bookSummaryCache = Path.Combine(cacheDirectory, "book_summary.txt");
    string overallSummary;
    
    if (File.Exists(bookSummaryCache))
    {
        Console.WriteLine("Loading cached book summary...\n");
        overallSummary = await File.ReadAllTextAsync(bookSummaryCache);
    }
    else
    {
        overallSummary = await llama.SummarizeTextAsync(
            $"Book: {bookTitle}\n\nChapter summaries:\n{combinedSummaries}\n\nProvide an overall summary of this book:",
            "a book",
            maxTokens: 3000);
        await File.WriteAllTextAsync(bookSummaryCache, overallSummary);
    }
    
    Console.WriteLine("=== Book Summary ===");
    Console.WriteLine(overallSummary);
}

static async Task AskChapterQuestion(LlamaService llama, List<Chapter> chapters, string cacheDirectory)
{
    Console.Write($"\nEnter chapter number (1-{chapters.Count}): ");
    if (int.TryParse(Console.ReadLine(), out int chapterNum) && chapterNum >= 1 && chapterNum <= chapters.Count)
    {
        var chapter = chapters.FirstOrDefault(c => c.Number == chapterNum);
        if (chapter == null)
        {
            Console.WriteLine("Chapter not found.");
            return;
        }
        
        Console.Write("Enter your question: ");
        var question = Console.ReadLine();
        
        if (string.IsNullOrWhiteSpace(question))
        {
            Console.WriteLine("Question cannot be empty.");
            return;
        }
        
        Console.WriteLine("\nThinking...\n");
        var answer = await llama.AnswerQuestionAsync(chapter.Text, question, maxTokens: 400);
        
        Console.WriteLine("=== Answer ===");
        Console.WriteLine(answer);
    }
    else
    {
        Console.WriteLine("Invalid chapter number.");
    }
}

static async Task AskBookQuestion(LlamaService llama, List<Chapter> chapters, string bookTitle, string cacheDirectory)
{
    Console.Write("Enter your question about the book: ");
    var question = Console.ReadLine();
    
    if (string.IsNullOrWhiteSpace(question))
    {
        Console.WriteLine("Question cannot be empty.");
        return;
    }
    
    // Step 1: Load all chapter summaries
    Console.WriteLine("\nLoading chapter summaries...");
    var chapterSummaries = await GetOrGenerateChapterSummaries(llama, chapters, cacheDirectory);
    
    // Step 2: Determine most relevant chapter(s)
    Console.WriteLine("Identifying most relevant chapter...\\n");
    var allSummaries = string.Join("\\n\\n", chapterSummaries);
    var relevancePrompt = $"<|start_header_id|>system<|end_header_id|>\\n\\nYou are a helpful assistant that identifies which chapter is most relevant to a question.<|eot_id|><|start_header_id|>user<|end_header_id|>\\n\\nBook: {bookTitle}\\n\\nChapter Summaries:\\n{allSummaries}\\n\\nQuestion: {question}\\n\\nWhich chapter number (just the number) is most relevant to answer this question? Reply with ONLY the chapter number.<|eot_id|><|start_header_id|>assistant<|end_header_id|>\\n\\n";
    
    var relevantChapterResponse = await llama.GenerateAsync(relevancePrompt, maxTokens: 10);
    var relevantChapterStr = new string(relevantChapterResponse.Where(char.IsDigit).ToArray());
    
    // Step 3: Answer using summaries + full relevant chapter
    Console.WriteLine("Thinking...\n");
    string context;
    
    if (int.TryParse(relevantChapterStr, out int relevantChapterNum))
    {
        var relevantChapter = chapters.FirstOrDefault(c => c.Number == relevantChapterNum);
        if (relevantChapter != null)
        {
            Console.WriteLine($"Using full text from chapter {relevantChapter.Number} plus all summaries...\n");
            context = $"Book: {bookTitle}\n\nAll Chapter Summaries:\n{allSummaries}\n\nFull Text of Most Relevant Chapter {relevantChapter.Number}:\n{relevantChapter.Text}";
        }
        else
        {
            Console.WriteLine("Using all chapter summaries...\n");
            context = $"Book: {bookTitle}\n\nChapter Summaries:\n{allSummaries}";
        }
    }
    else
    {
        Console.WriteLine("Using all chapter summaries...\n");
        context = $"Book: {bookTitle}\n\nChapter Summaries:\n{allSummaries}";
    }
    
    var answer = await llama.AnswerQuestionAsync(context, question, maxTokens: 500);
    
    Console.WriteLine("=== Answer ===");
    Console.WriteLine(answer);
}

static void ListChapters(List<Chapter> chapters)
{
    Console.WriteLine("\n=== Chapters/Sections ===");
    foreach (var chapter in chapters)
    {
        var preview = chapter.Text.Length > 100 
            ? chapter.Text.Substring(0, 100) + "..."
            : chapter.Text;
        
        // Clean up whitespace for preview
        preview = string.Join(" ", preview.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        
        Console.WriteLine($"\n{chapter.Number}. {preview}");
    }
}

// Record for chapter data
record Chapter(int Number, string Text);

