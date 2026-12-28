using Microsoft.Win32;
using RegeditCustomSchemeViewer.Models;
using System.IO;
using System.Text.RegularExpressions;

namespace RegeditCustomSchemeViewer.Services;

public sealed class RegistrySchemeScanner : IRegistrySchemeScanner
{
    private const string ClassesPath = @"Software\Classes";
    private static readonly Regex QuotedExecutable = new(@"^\s*""(?<path>[^""]+\.exe)""", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex UnquotedExecutable = new(@"^\s*(?<path>.+?\.exe)(?:\s|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public Task<IReadOnlyList<RegisteredScheme>> ScanAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<RegisteredScheme>>(() =>
        {
            var schemes = new Dictionary<string, RegisteredScheme>(StringComparer.OrdinalIgnoreCase);
            RegistryView[] views = Environment.Is64BitOperatingSystem
                ? [RegistryView.Registry64, RegistryView.Registry32]
                : [RegistryView.Default];

            foreach (RegistryView view in views)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ScanHive(RegistryHive.CurrentUser, view, schemes);
                ScanHive(RegistryHive.LocalMachine, view, schemes);
            }

            return schemes.Values.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }, cancellationToken);
    }

    private static void ScanHive(
        RegistryHive hive,
        RegistryView view,
        IDictionary<string, RegisteredScheme> schemes)
    {
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
            using RegistryKey? classes = baseKey.OpenSubKey(ClassesPath);
            if (classes is null)
                return;

            foreach (string scheme in classes.GetSubKeyNames())
            {
                if (!IsValidScheme(scheme) || schemes.ContainsKey(scheme))
                    continue;

                try
                {
                    using RegistryKey? protocolKey = classes.OpenSubKey(scheme);
                    if (protocolKey is null ||
                        !protocolKey.GetValueNames().Contains("URL Protocol", StringComparer.OrdinalIgnoreCase))
                        continue;

                    using RegistryKey? commandKey = protocolKey.OpenSubKey(@"shell\open\command");
                    string? command = commandKey?.GetValue(null) as string;
                    if (string.IsNullOrWhiteSpace(command))
                        continue;

                    command = Environment.ExpandEnvironmentVariables(command.Trim());
                    string? executable = ExtractExecutable(command);
                    string? friendlyName = protocolKey.GetValue("FriendlyTypeName") as string;
                    string? defaultName = protocolKey.GetValue(null) as string;
                    string displayName = !string.IsNullOrWhiteSpace(friendlyName)
                        ? Environment.ExpandEnvironmentVariables(friendlyName)
                        : !string.IsNullOrWhiteSpace(defaultName)
                            ? defaultName
                            : scheme;

                    schemes[scheme] = new RegisteredScheme
                    {
                        Scheme = scheme,
                        DisplayName = displayName,
                        Command = command,
                        ExecutablePath = executable
                    };
                }
                catch (UnauthorizedAccessException)
                {
                    // Ignore inaccessible registrations and continue scanning.
                }
                catch (System.Security.SecurityException)
                {
                    // Ignore inaccessible registrations and continue scanning.
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // A registry view may not be readable in restricted environments.
        }
        catch (System.Security.SecurityException)
        {
            // A registry view may not be readable in restricted environments.
        }
    }

    private static string? ExtractExecutable(string command)
    {
        Match match = QuotedExecutable.Match(command);
        if (!match.Success)
            match = UnquotedExecutable.Match(command);

        if (!match.Success)
            return null;

        string path = match.Groups["path"].Value.Trim();
        return File.Exists(path) ? path : path;
    }

    private static bool IsValidScheme(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128 ||
            !char.IsAsciiLetter(value[0]))
            return false;

        return value.Skip(1).All(c =>
            char.IsAsciiLetterOrDigit(c) || c is '+' or '.' or '-');
    }
}
