using Common;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Client
{
    internal class ChatClient
    {
        private readonly string _serverIp;
        private readonly int _serverPort;
        private TcpClient? _client;
        private StreamWriter? _writer;
        private StreamReader? _reader;
        private readonly Dictionary<string, Func<string[], Task>> _commandHandlers = new();

        public ChatClient(string serverIp, int serverPort)
        {
            _serverIp = serverIp;
            _serverPort = serverPort;
            _commandHandlers.Add("msg", async parts =>
            {
                if (parts.Length < 3)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("Invalid message format. Use '/msg username message'.");
                    Console.ResetColor();
                    return;
                }
                if (_writer != null)
                {
                    await _writer.WriteLineAsync(JsonSerializer.Serialize(new Message
                    {
                        Content = parts[2],
                        TargetUser = parts[1]
                    }));
                }
            });
            _commandHandlers.Add("list", async _ =>
            {
                if (_writer != null)
                {
                    await _writer.WriteLineAsync(JsonSerializer.Serialize(new Message
                    {
                        Content = "/list"
                    }));
                }
            });
        }

        public async Task StartAsync()
        {
            Console.Write("Enter your username: ");
            string? userName = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(userName))
            {
                Console.WriteLine("Username cannot be empty.");
                return;
            }

            try
            {
                _client = new TcpClient();

                // Nastavíme timeout pro připojení
                var connectTask = _client.ConnectAsync(_serverIp, _serverPort);
                if (await Task.WhenAny(connectTask, Task.Delay(5000)) != connectTask)
                {
                    Console.WriteLine("Connection timed out.");
                    return;
                }

                Console.WriteLine("Connected to server!");

                var stream = _client.GetStream();
                _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                _reader = new StreamReader(stream, new UTF8Encoding(false));

                // Představíme se serveru
                await _writer.WriteLineAsync(userName);

                // Začneme asynchronně přijímat a odesílat zprávy
                var receiveTask = ReceiveMessagesAsync();
                var sendTask = SendMessagesAsync();

                await Task.WhenAny(receiveTask, sendTask);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
            finally
            {
                _client?.Close();
                Console.WriteLine("Disconnected from server.");
            }
        }

        private async Task ReceiveMessagesAsync()
        {
            if (_reader == null) return;

            try
            {
                while (true)
                {
                    string? line = await _reader.ReadLineAsync();
                    if (line == null)
                    {
                        Console.WriteLine("Connection to the server lost.");
                        return;
                    }

                    var message = JsonSerializer.Deserialize<Message>(line);
                    if (message != null)
                    {
                        // Rozlišení systémových zpráv
                        if (message.IsSystem)
                        {
                            Console.ForegroundColor = ConsoleColor.Yellow;
                            Console.WriteLine($"[System]: {message.Content}");
                            Console.ResetColor();
                        }
                        else
                        {
                            Console.WriteLine(message.Content);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error receiving messages: {ex.Message}");
            }
            finally
            {
                Console.WriteLine("Disconnected. You can restart the client to reconnect.");
            }
        }

        private async Task SendMessagesAsync()
        {
            if (_writer == null) return;

            try
            {
                while (true)
                {
                    string? messageContent = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(messageContent)) continue;

                    await HandleInputAsync(messageContent);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending messages: {ex.Message}");
            }
        }

        private async Task HandleInputAsync(string input)
        {
            if (_writer == null) return;

            if (input.StartsWith("/"))
            {
                var parts = input.Substring(1).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return;
                var command = parts[0].ToLower();
                if (_commandHandlers.TryGetValue(command, out var handler))
                {
                    await handler(parts);
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"Unknown command: {command}");
                    Console.ResetColor();
                }
            }
            else
            {
                await _writer.WriteLineAsync(JsonSerializer.Serialize(new Message
                {
                    Content = input
                }));
            }
        }
    }
}
