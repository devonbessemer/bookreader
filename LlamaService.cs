using LLama;
using LLama.Common;
using LLama.Sampling;

namespace BookReader;

public class LlamaService : IDisposable
{
    private readonly LLamaWeights _model;
    private readonly LLamaContext _context;
    private readonly string _modelPath;
    private readonly string _logsDirectory;
    private int _requestCounter = 0;

    public LlamaService(string modelPath, string logsDirectory, uint contextSize = 131072)
    {
        _modelPath = modelPath;
        _logsDirectory = logsDirectory;
        Directory.CreateDirectory(_logsDirectory);
        
        var parameters = new ModelParams(_modelPath)
        {
            ContextSize = contextSize,
            GpuLayerCount = 99 // Offload to GPU - set to 0 for CPU only
        };

        _model = LLamaWeights.LoadFromFile(parameters);
        _context = _model.CreateContext(parameters);
    }

    public async Task<string> SummarizeTextAsync(string text, string textType = "text", int maxTokens = 500)
    {
        var prompt = $"""
            <|start_header_id|>system<|end_header_id|>
            
            You are a helpful assistant that provides clear, concise summaries of {textType}.  Do not include any other text other than the summary.<|eot_id|><|start_header_id|>user<|end_header_id|>
            
            Please summarize the following text in a clear and concise manner:
            
            {text}<|eot_id|><|start_header_id|>assistant<|end_header_id|>
            
            """;

        return await GenerateResponseAsync(prompt, maxTokens);
    }

    public async Task<string> AnswerQuestionAsync(string context, string question, int maxTokens = 500)
    {
        var prompt = $"""
            <|start_header_id|>system<|end_header_id|>
            
            You are a helpful assistant that answers questions based on the provided context. Answer concisely and accurately based only on the information given.<|eot_id|><|start_header_id|>user<|end_header_id|>
            
            Context:
            {context}
            
            Question: {question}<|eot_id|><|start_header_id|>assistant<|end_header_id|>
            
            """;

        return await GenerateResponseAsync(prompt, maxTokens);
    }

    public async Task<string> GenerateAsync(string prompt, int maxTokens = 500)
    {
        return await GenerateResponseAsync(prompt, maxTokens);
    }

    private async Task<string> GenerateResponseAsync(string prompt, int maxTokens)
    {
        // Log the prompt
        var requestId = Interlocked.Increment(ref _requestCounter);
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var logFileName = $"{timestamp}_{requestId:D4}_prompt.txt";
        var logFilePath = Path.Combine(_logsDirectory, logFileName);
        await File.WriteAllTextAsync(logFilePath, prompt);
        
        var executor = new StatelessExecutor(_model, _context.Params);
        
        var inferenceParams = new InferenceParams
        {
            MaxTokens = maxTokens,
            AntiPrompts = new List<string> { "<|eot_id|>", "<|end_of_text|>" },
            SamplingPipeline = new DefaultSamplingPipeline
            {
                Temperature = 1.0f,
                TopP = 0.9f,
                TopK = 40
            }
        };

        var result = new System.Text.StringBuilder();
        
        await foreach (var token in executor.InferAsync(prompt, inferenceParams))
        {
            result.Append(token);
        }

        var response = result.ToString().Trim();
        
        // Log the response
        var responseLogFileName = $"{timestamp}_{requestId:D4}_response.txt";
        var responseLogFilePath = Path.Combine(_logsDirectory, responseLogFileName);
        await File.WriteAllTextAsync(responseLogFilePath, response);
        
        return response;
    }

    public void Dispose()
    {
        _context?.Dispose();
        _model?.Dispose();
    }
}
