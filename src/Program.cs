using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Text.Json;
using System.Text.Json.Nodes;

if (args.Length < 2 || args[0] != "-p")
{
    throw new Exception("Usage: program -p <prompt>");
}

var prompt = args[1];

if (string.IsNullOrEmpty(prompt))
{
    throw new Exception("Prompt must not be empty");
}

var apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
var baseUrl = Environment.GetEnvironmentVariable("OPENROUTER_BASE_URL") ?? "https://openrouter.ai/api/v1";

if (string.IsNullOrEmpty(apiKey))
{
    throw new Exception("OPENROUTER_API_KEY is not set");
}

var client = new ChatClient(
    model: "anthropic/claude-haiku-4.5",
    credential: new ApiKeyCredential(apiKey),
    options: new OpenAIClientOptions { Endpoint = new Uri(baseUrl) }
);

var readFileTool = ChatTool.CreateFunctionTool(
    functionName: "Read",
    functionDescription: "Read a file",
    functionParameters: BinaryData.FromString(@"{
        ""type"": ""function"",
        ""function"": {
            ""name"": ""ReadTool"",
            ""description"": ""Read and return the contents of a file"",
            ""parameters"": {
                ""type"": ""object"",
                ""properties"": {
                    ""filepath"":{
                    ""type"": ""string"",
                    ""description"": ""The path to the file to read""
                        }
                    }
                },
            ""required"": [""filepath""]
        }
    }")
    );
var chatCompletionOptions = new ChatCompletionOptions();
chatCompletionOptions.Tools.Add(readFileTool);
chatCompletionOptions.Temperature = 5;

ChatCompletion response = client.CompleteChat(
    [new UserChatMessage(prompt)], chatCompletionOptions
);

if (response.ToolCalls.Count > 0 && response.ToolCalls != null)
{
    var tool = response.ToolCalls.FirstOrDefault();
    var toolArgs = JsonDocument.Parse(tool.FunctionArguments);
    var filePath = toolArgs.RootElement.GetProperty("filepath").GetString();
    string filePathResult = File.ReadAllText(filePath);

    List<ChatMessage> messages = new List<ChatMessage> {

    new UserChatMessage(prompt), // keep original user message
    new ToolChatMessage(tool.Id, filePathResult)
    };
    messages.Add(new ToolChatMessage(tool.Id, filePathResult));

    response = client.CompleteChat(messages, chatCompletionOptions);
    Console.WriteLine(response.Content[0].Text);
    return;
}

if (response.Content == null || response.Content.Count == 0)
{
    throw new Exception("No choices in response");
}

// You can use print statements as follows for debugging, they'll be visible when running tests.
Console.Error.WriteLine("Logs from your program will appear here!");

// TODO: Uncomment the line below to pass the first stage
 Console.Write(response.Content[0].Text);
