# Regedit Custom Scheme Viewer

A Windows WPF desktop application for viewing URL protocol handlers registered in the Windows Registry.

## Features

- Scan URL protocol registrations in the current-user and local-machine registry hives.
- Inspect both 64-bit and 32-bit registry views on 64-bit Windows.
- Display the protocol name, application name, and executable icon when available.
- Reveal the executable in Windows Explorer.
- Add custom entries to the local application list.
- Hide or remove entries from the list without modifying Windows Registry.
- Fluent interface built with [WPF UI](https://github.com/lepoco/wpfui).

## Requirements

- Windows 10/11
- .NET 11 SDK

## Build

Open the solution in Visual Studio or run:

    dotnet restore
    dotnet build RegeditCustomSchemeViewer.slnx -c Release

The local list is stored in %LOCALAPPDATA%\\RegeditCustomSchemeViewer\\schemes.db.
