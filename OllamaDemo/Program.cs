using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OllamaDemo
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            var model = "phi4-mini";


            using var http = new HttpClient { BaseAddress = new Uri("http://localhost:11434") };

            var messages = new List<Message>
{
    new("system",
        """
        Du är en API-assistent.

        Viktig regel: Hitta inte på fakta. Om användarens fråga är för bred eller saknar detaljer,
        svara kort och generellt och skriv att detaljer kan variera.

        När jag skriver /json ska du returnera ENDAST giltig JSON (ingen markdown, inga kodblock).
        JSON måste följa exakt detta schema:
        {
          "summary": "max 200 tecken",
          "bullets": ["max 5 punkter, varje punkt max 120 tecken"]
        }

        Om du inte kan följa reglerna, returnera:
        { "summary": "error", "bullets": ["förklaring"] }
        """)
};


            Console.WriteLine("Ollama Console Chat (skriv /exit för att avsluta)");
            Console.WriteLine();

            while (true)
            {
                Console.Write("Du: ");
                var input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                    continue;

                if (input.Equals("/exit", StringComparison.OrdinalIgnoreCase))
                    break;

                var isJsonMode = false;

                if (input.StartsWith("/json ", StringComparison.OrdinalIgnoreCase))
                {
                    isJsonMode = true;
                    var actual = input.Substring(6);
                    messages.Add(new Message("user", actual + "\n\nSvara ENDAST med JSON enligt schema."));
                }
                else
                {
                    messages.Add(new Message("user", input));
                }



                var request = new
                {
                    model,
                    stream = false,
                    messages
                };

                try
                {
                    var response = await http.PostAsJsonAsync("/api/chat", request);
                    response.EnsureSuccessStatusCode();

                    var data = await response.Content.ReadFromJsonAsync<OllamaChatResponse>();

                    var assistantText = data?.Message?.Content?.Trim() ?? "Inget svar";

                    if (isJsonMode)
                    {
                        var parsed = TryParseJsonAnswer(assistantText);

                        if(parsed is null)
                        {
                            Console.WriteLine("AI (JSON): Kunde inte tolka JSON-svaret.");
                            Console.WriteLine("Raw:");
                            Console.WriteLine(assistantText);
                            Console.WriteLine();
                        } else
                        {
                            Console.WriteLine("AI (JSON)");
                            Console.WriteLine($"Summary: {parsed.Summary}");
                            if (parsed.Bullets.Count > 0)
                            {
                                Console.WriteLine("Bullets:");
                                foreach (var b in parsed.Bullets)
                                    Console.WriteLine($"- {b}");
                            }
                            Console.WriteLine();
                        }
                    }
                    else
                    {
                        Console.WriteLine($"AI: {assistantText}");
                        Console.WriteLine();
                    }

                    messages.Add(new Message("assistant", assistantText));
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Fel: " + ex.Message);
                    Console.WriteLine();
                }


            }

        }

        static JsonAnswer? TryParseJsonAnswer(string text)
        {
            try
            {
                text = text.Trim();

                // Ta bort ```json och ```
                if (text.StartsWith("```"))
                {
                    var firstNewline = text.IndexOf('\n');
                    var lastFence = text.LastIndexOf("```");

                    if (firstNewline > -1 && lastFence > firstNewline)
                    {
                        text = text.Substring(firstNewline + 1, lastFence - firstNewline - 1);
                    }
                }

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                return JsonSerializer.Deserialize<JsonAnswer>(text, options);
            }
            catch
            {
                return null;
            }
        }

    }
    public sealed record Message(string role, string content);
    public sealed class OllamaChatResponse
    {
        public OllamaMessage? Message { get; set; }
    }
    public sealed class OllamaMessage
    {
        public string? Role { get; set; }
        public string? Content { get; set; }

    }

    public sealed class JsonAnswer
    {
        [JsonPropertyName("summary")]
        public string? Summary { get; set; }

        [JsonPropertyName("bullets")]
        public List<string> Bullets { get; set; } = new();
    }
}
