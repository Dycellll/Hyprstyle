static class Dependencies
{
    public static bool IsFound(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('/'))
            return false;

        const UnixFileMode executable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        string path = Environment.GetEnvironmentVariable("PATH") ?? "";

        foreach (var directory in path.Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Join(directory, name);

            try
            {
                if (File.Exists(candidate) && (File.GetUnixFileMode(candidate) & executable) != 0)
                    return true;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return false;
    }
}
