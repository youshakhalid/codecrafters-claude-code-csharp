using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Diagnostics;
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
        ""type"": ""object"",
        ""properties"": {
            ""file_path"": {
                ""type"": ""string"",
                ""description"": ""The path to the file to read""
            }
        },
        ""required"": [""file_path""]
    }")
    );

var WriteFileTool = ChatTool.CreateFunctionTool(
    functionName: "Write",
    functionDescription: "Write to a file",
    functionParameters: BinaryData.FromString(@"{
        ""type"": ""object"",
        ""properties"": {
            ""file_path"": {
                ""type"": ""string"",
                ""description"": ""The path to the file to write""
            },
            ""content"": {
                ""type"":""string"",
                ""description"":""The full text content that should be written into the file""
            }
        },
        ""required"": [""file_path"",""content""]
    }")
    );
var bashTool = ChatTool.CreateFunctionTool(
    functionName: "Bash",
    functionDescription: "Execute a shell command",
    functionParameters: BinaryData.FromString(@"{
        ""type"": ""object"",
        ""properties"": {
            ""command"": {
                ""type"": ""string"",
                ""description"": ""The command to execute""
            }
        },
        ""required"": [""command""]
    }")
    );


var chatCompletionOptions = new ChatCompletionOptions();
chatCompletionOptions.Tools.Add(readFileTool);
chatCompletionOptions.Tools.Add(WriteFileTool);
chatCompletionOptions.Tools.Add(bashTool);

List<ChatMessage> userChatMessages = new List<ChatMessage>
{
new UserChatMessage(prompt)
};

ChatCompletion response;

do
{
    response = client.CompleteChat(
    userChatMessages, chatCompletionOptions);

    //Check if tool call exist
    if (response.ToolCalls.Count > 0)
    {
        userChatMessages.Add(new AssistantChatMessage(response.ToolCalls));
        ChatToolCall tool = response.ToolCalls.FirstOrDefault();

        if(tool.FunctionName == "Read")
        {
            var toolArgs = JsonDocument.Parse(tool.FunctionArguments);
            var filePath = toolArgs.RootElement.GetProperty("file_path").GetString();
            string result = File.ReadAllText(filePath);
            userChatMessages.Add(new ToolChatMessage(tool.Id, result));
        }

        if (tool.FunctionName == "Write")
        {
            var toolArgs = JsonDocument.Parse(tool.FunctionArguments);
            var filePath = toolArgs.RootElement.GetProperty("file_path").GetString();
            var fileContent = toolArgs.RootElement.GetProperty("content").GetString();
            File.WriteAllText(filePath, fileContent);
            userChatMessages.Add(new ToolChatMessage(tool.Id, "File written successfully"));
        }
        if(tool.FunctionName == "Bash")
        {
            var toolArgs = JsonDocument.Parse(tool.FunctionArguments);
            var fileCommand = toolArgs.RootElement.GetProperty("command").GetString();
            var processStartInfo = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = $"-c \"{fileCommand}\"",
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };

            using var process = new Process { StartInfo = processStartInfo };
            process.Start();

            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();

            process.WaitForExit();

            string result = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
            userChatMessages.Add(new ToolChatMessage(tool.Id, result));
        }

    }

} while (response.ToolCalls.Count > 0);

    if (response.Content == null || response.Content.Count == 0)
{
    throw new Exception("No choices in response");
}

// You can use print statements as follows for debugging, they'll be visible when running tests.
Console.Error.WriteLine("Logs from your program will appear here!");

// TODO: Uncomment the line below to pass the first stage
 Console.Write(response.Content[0].Text);
