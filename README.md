# Export Speed Demo

A small Windows app that shows how I made a slow data export faster.

At work I fixed an export that converted old production results into reporting tables.
It handled one result at a time and was very slow. I can't share that code or data, so
this is new code with invented data that shows the same kind of problem and the same method.

## What it does

The app creates a set of invented production results and exports them twice:

| | Before | After |
|---|---|---|
| Reading | One query per result | One query for everything |
| Converting | One result at a time | Several batches in parallel |
| Writing | One `INSERT` per row | `SqlBulkCopy` into staging tables |
| Duplicates | One check per result | Removed in one step at the end |
| Temporary database errors | Stops | The batch is rolled back and tried again |

It then compares both outputs. The result only counts if they contain exactly the same data.

There are no artificial delays in the slow version. It is slow because it makes about
28 database calls for every result.

## Results

One run on my PC with 2,000 results (49,000 measurements), SQL Server Developer Edition:

| | Time |
|---|---|
| Before | 42.87 s |
| After | 2.18 s |

That is 19.7 times faster, with exactly the same data. Your times will be different: they
depend on the PC, the database and the number of results.

## Run it

You need Windows, Visual Studio with .NET desktop development, and SQL Server LocalDB,
Express or Developer. There are no NuGet packages to install.

1. Open `ExportSpeedDemo.sln` and set `ExportSpeedDemo` as the startup project.
2. Press F5, then click **Run demo**.
3. No LocalDB? Change the server name to your own, for example `localhost` or `.\SQLEXPRESS`.
   Leave the user empty for a Windows login.

The app creates a database called `ExportSpeedDemo` and only uses that one.
Delete it when you are done.

`ExportSpeedDemo.Checks` contains small checks that run without a database.

## Where to look

- `SlowExporter.cs`: the version before
- `FastExporter.cs`: the version after
- `BatchPipeline.cs`: runs the batches in parallel, with cancel and error handling
- `Sql.cs`: all the SQL

Built with C#, .NET Framework 4.8, WinForms and SQL Server.
