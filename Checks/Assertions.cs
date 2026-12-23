global using static Assertions;

internal static class Assertions
{
    internal static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
        Console.WriteLine($"OK  {message}");
    }
}
