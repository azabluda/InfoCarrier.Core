# Northwind for .NET MAUI

Run the Northwind Blazor sample in a Windows desktop window with .NET 11. The app uses the
same Razor pages, styles, and InfoCarrier connection setup as [Northwind.Client](../Northwind.Client/).
It has no local database.

## Start the server

From the repository root, run:

```powershell
dotnet run --project samples/Northwind.Server
```

Leave the server running while you open the app.

## Run on Windows

Install the .NET MAUI Windows workload for the .NET 11 SDK. The app uses the WebView2 runtime.

```powershell
dotnet workload install maui-windows --version 11.0.100
dotnet run --project samples/Northwind.Maui
```

The app connects to `http://localhost:5199` when it starts. Set `NORTHWIND_SERVER_URL` before launch
to use a different server address.

In Visual Studio, find Northwind.Maui under samples and choose Build from its context menu.
To include the app in Build Solution, select its Build check box in Configuration Manager.

## Try the sample

- Use Customers to filter, sort, and page through records on the server.
- Use Order to load the customer and lines on demand. Change several quantities and save them in
  one `SaveChanges` call.
- Use Transfer to commit a transaction. Select Force a failure part-way to see the rollback and
  check the stored values.

Open an entry in the Wire panel to see the operation, elapsed time, byte counts, request, and
response. The panel sits on the right in a desktop window.

## Feedback

[Report a problem](https://github.com/azabluda/InfoCarrier.Core/issues/new).
