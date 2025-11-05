// See https://aka.ms/new-console-template for more information
using Client;

ChatClient client = new("192.168.0.2", 6464);
client.StartAsync().Wait();
