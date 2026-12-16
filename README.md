# Hailstorm

A lightweight API testing framework for acceptance and performance tests.

[![Build Project](https://github.com/loresoft/Hailstorm/actions/workflows/dotnet.yml/badge.svg)](https://github.com/loresoft/Hailstorm/actions/workflows/dotnet.yml)
[![Coverage Status](https://coveralls.io/repos/github/loresoft/Hailstorm/badge.svg?branch=main)](https://coveralls.io/github/loresoft/Hailstorm?branch=main)
[![Hailstorm](https://img.shields.io/nuget/v/Hailstorm.svg)](https://www.nuget.org/packages/Hailstorm/)

Write your API tests in C# and use them two ways: run a test once to verify that the API works, or run it thousands of times concurrently to measure how it performs under load.

- **Plain .NET:** a test is a console app that uses dependency injection, configuration, and logging as any other .NET app does
- **Realistic load:** set the iterations, concurrency, and random delays, and [mix common and rare cases](#random-test-data)
- **Clear results:** percentiles for each step, in the console and in a markdown file
- **Ready for CI:** the [exit code](#exit-code) tells whether the test passed

## Contents

- [Quick start](#quick-start)
- [Concepts](#concepts)
- [Steps](#steps)
- [Configuration](#configuration)
- [Command line](#command-line)
- [Reports](#reports)
- [Sample](#sample)

## Quick start

Hailstorm requires .NET 10 or later. Create a console app and add the packages:

```shell
dotnet new console -n ShopTests
cd ShopTests
dotnet add package Hailstorm
dotnet add package Microsoft.Extensions.Http
```

Replace `Program.cs`. This test lists the products of a shop, then views one of them:

```csharp
using System.Net.Http.Json;

using Hailstorm;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

var builder = HailstormHost.CreateBuilder(args);

// the address comes from the settings or the command line
builder.Services.AddHttpClient<ShopClient>((services, client) =>
    client.BaseAddress = services.GetRequiredService<IOptions<HailstormOptions>>().Value.GetAddress());

// "Browse" is the name of the scenario, and connects it to its steps
builder.Services
    .AddKeyedTransient<IScenario, BrowseScenario>("Browse")
    .AddKeyedTransient<ISequenceStep<BrowseState>, ListProductsStep>("Browse")
    .AddKeyedTransient<ISequenceStep<BrowseState>, ViewProductStep>("Browse");

using var host = builder.Build();

return await host.RunScenariosAsync(args);

public record Product(int Id, string Name, decimal Price);

public class ShopClient(HttpClient client)
{
    public Task<Product[]?> GetProductsAsync(CancellationToken cancellationToken)
        => client.GetFromJsonAsync<Product[]>("products", cancellationToken);

    public Task<Product?> GetProductAsync(int id, CancellationToken cancellationToken)
        => client.GetFromJsonAsync<Product>($"products/{id}", cancellationToken);
}

// passes data from one step to the next
public class BrowseState
{
    public Product[] Products { get; set; } = [];
}

public class BrowseScenario : Scenario<BrowseState>;

public class ListProductsStep(ShopClient client) : ISequenceStep<BrowseState>
{
    public async Task ExecuteAsync(ScenarioContext<BrowseState> context)
    {
        context.State.Products = await client.GetProductsAsync(context.CancellationToken) ?? [];

        // fails the step when there are no products
        Ensure.NotEmpty(context.State.Products);
    }
}

public class ViewProductStep(ShopClient client) : ISequenceStep<BrowseState>
{
    public async Task ExecuteAsync(ScenarioContext<BrowseState> context)
    {
        var expected = Random.Shared.GetItems(context.State.Products, 1)[0];
        var actual = await client.GetProductAsync(expected.Id, context.CancellationToken);

        // fails the step when the product is not the same as in the list
        Ensure.Equal(expected, actual);
    }
}
```

Add `appsettings.json`:

```json
{
  "Hailstorm": {
    "Host": "http://localhost:5080",
    "Scenarios": {
      "Browse": {
        "Iterations": 1000,
        "Concurrency": 10
      }
    }
  }
}
```

Copy it to the output directory, in `ShopTests.csproj`:

```xml
<ItemGroup>
  <None Update="appsettings*.json" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

The example works with the service of the [sample](#sample), which listens on this address. Start the service, then run the test:

```shell
dotnet run
```

```text
Browse
Completed 1000 of 1000 iterations in 0.1 s with concurrency 10. Times are in
milliseconds, for passed results only.

 Step          Pass  Fail  Cancel     /Sec  P50  P95   Max
───────────────────────────────────────────────────────────
 ListProducts  1000     0       0  11571.5  0.1  0.1  57.5
 ViewProduct   1000     0       0  11571.5  0.1  0.1   1.7
───────────────────────────────────────────────────────────
 Iteration     1000     0       0  11571.5  0.2  0.3  59.1

HTTP requests: 2000, 23143.0 per second

Result: Passed in 0.1 s
Total iterations: 1000 (1000 passed, 0 failed, 0 canceled)
Total HTTP requests: 2000
```

[Reports](#reports) explains the columns.

## Concepts

| Term          | Meaning                                                                                        |
| ------------- | ---------------------------------------------------------------------------------------------- |
| **Scenario**  | A named test, registered as a keyed `IScenario` service. The service key is its name           |
| **Step**      | One action, such as a request. An `ISequenceStep<TState>` service with the key of its scenario |
| **Sequence**  | The steps of a scenario, in the order they run                                                 |
| **Iteration** | One run of the sequence, like one visit of one customer                                        |
| **State**     | An object that the steps of one iteration share                                                |

Scenarios run one after the other, so that they do not affect each other's times. The iterations of a scenario run at the same time, up to its concurrency.

Every iteration has its own state, service scope, and `ScenarioContext`. Scenarios can share steps that use the same type of state.

## Steps

A step passes when it completes, and fails when it throws an exception. Use [`Ensure`](#checks), any assertion library, or throw an exception.
When a step fails, the remaining steps of its iteration are skipped. Other iterations continue.

### Context

| Member                          | Use                                                              |
| ------------------------------- | ---------------------------------------------------------------- |
| `State`                         | Passes data between the steps                                    |
| `Parameters`                    | Values from configuration and the command line                   |
| `Services`                      | The services scoped to the iteration                             |
| `Logger`                        | Writes logs that are shown with [`--verbose`](#verbose-logs)     |
| `Reporter`                      | Writes a line to the console while the progress bar is displayed |
| `Scenario`, `Iteration`, `Step` | What is running. The first iteration is 1                        |
| `CancellationToken`             | Canceled when the run is stopped with Ctrl+C                     |
| `Cancel(reason)`                | Ends the iteration after this step, without failing it           |

Pass `CancellationToken` to each request, so that Ctrl+C stops the test at once. The report is still written, and steps that were interrupted are reported as canceled. A second Ctrl+C ends the process.

Use `Cancel` when an iteration has nothing more to do, such as a customer who leaves before the checkout. It is reported as canceled.

### Checks

`Ensure` checks a value, and fails the step when the value is not as expected. The expected value comes first:

```csharp
var order = await client.GetOrderAsync(id, context.CancellationToken);

Ensure.NotNull(order);
Ensure.Equal(25m, order.Total);
Ensure.True(order.Items.Any(item => item.IsGift), "The order has no gift.");

// the API must reject the request
await Ensure.FailsAsync(HttpStatusCode.NotFound, client.GetOrderAsync(Guid.Empty, context.CancellationToken));
```

The message contains the code of the checked value, so you do not have to write it:

```text
order.Total is '20' but '25' was expected.
```

| Method              | Passes when                                                                |
| ------------------- | -------------------------------------------------------------------------- |
| `True`, `False`     | The condition is true or false. The optional text is the whole message     |
| `Equal`, `NotEqual` | The values are equal or not. For lists, use `SequenceEqual`                |
| `AtLeast`, `AtMost` | The value is not below the minimum or above the maximum                    |
| `Null`              | The value is null                                                          |
| `NotNull`           | The value is not null. Returns the value                                   |
| `Empty`             | The text is null or blank, or the list is null or has no items             |
| `NotEmpty`          | The text is not blank, or the list has items. Returns the text or the list |
| `Count`             | The list has this number of items                                          |
| `Single`            | The list has exactly one item. Returns the item                            |
| `Contains`          | An item of the list matches a condition. Returns the first match           |
| `SequenceEqual`     | The list has the expected items in the same order                          |
| `StatusCode`        | The `HttpResponseMessage` has this status code                             |
| `FailsAsync`        | The request throws an `HttpRequestException` with this status code         |
| `ThrowsAsync`       | The task throws this type of exception. Returns the exception              |

- To use a name instead of the code, add it as the last argument: `Ensure.Equal(25m, order.Total, "The total")`.
- Messages are written to the [report](#reports) and contain the compared values. To check a secret, use `True`, which does not show the values.

### Parameters

Parameters let you change a test without changing its code:

```csharp
// optional, with a default value. The type can be any IParsable<T>
var amount = context.Parameters.Get("Amount", 10m);

// fails the step when it is not set
var customer = context.Parameters.GetRequired("Customer");
```

Set them in the [configuration](#configuration), or with `-p Amount=25`.

### Initial state

Override `CreateState` to fill the state before the first step. It is called for each iteration:

```csharp
public class CheckoutScenario : Scenario<CheckoutState>
{
    protected override CheckoutState CreateState(ScenarioParameters parameters)
        => new() { Customer = parameters.GetRequired("Customer") };
}
```

An exception in `CreateState` stops the whole run, and no report is written.

### Order

Steps run in registration order. To change the position of a step, set its `Order`, which is 0 by default. The lowest runs first:

```csharp
public class LoginStep : ISequenceStep<CheckoutState>
{
    // before the steps that do not set an order
    public int Order => -1;

    public Task ExecuteAsync(ScenarioContext<CheckoutState> context) { ... }
}
```

To run the same step type at two positions, register it twice and rely on the registration order.
`Order` cannot do this, because it has the same value both times.

### Random test data

Choose by weight, so that a test can favor common cases and mix in rare ones.

`WeightedChoices` chooses from a fixed set of values and functions. The weight comes first:

```csharp
// 9 out of 10 customers buy one, the others buy 2 to 5
private static readonly WeightedChoices<int> Quantities = new()
{
    { 9, 1 },
    { 1, () => Random.Shared.Next(2, 6) },
};

var quantity = Quantities.Next();
```

A function is called only when it is chosen. For asynchronous functions, use a task as the type and await the result:

```csharp
var customers = new WeightedChoices<Task<Customer>>
{
    { 9, () => client.CreateCustomerAsync() },
    { 1, () => client.GetBlockedCustomerAsync() },
};

var customer = await customers.Next();
```

`NextWeighted` chooses from a list that has the weights in its items, such as data from the API:

```csharp
var product = Random.Shared.NextWeighted(products, product => product.Popularity);
```

Use `Random.Shared`, which is the default of `Next`, because other instances are not safe for concurrent iterations.

## Configuration

Settings are in the `Hailstorm` section:

```json
{
  "Hailstorm": {
    "Environment": "Testing",
    "Host": "https://api.example.com",
    "Nodes": {
      "Primary": "https://primary.example.com"
    },
    "Parameters": {
      "Amount": "10"
    },
    "Scenarios": {
      "Checkout": {
        "Iterations": 100,
        "Concurrency": 10,
        "StepDelay": 500,
        "StepJitter": 1000,
        "Sequence": [ "AddItem", "Pay" ],
        "Parameters": {
          "Amount": "25"
        }
      }
    }
  }
}
```

| Setting       | Use                                                                 | Default       |
| ------------- | ------------------------------------------------------------------- | ------------- |
| `Environment` | Name of the tested environment, shown in the report                 |               |
| `Host`        | Address of the API                                                  |               |
| `Nodes`       | Addresses of the servers behind `Host`, by name. Select with `Node` |               |
| `Node`        | Name of the node to test instead of `Host`                          |               |
| `ReportPath`  | Directory for the markdown report                                   | `TestResults` |
| `Parameters`  | Parameters for all scenarios                                        |               |
| `Scenarios`   | Settings of each scenario, by name                                  |               |

Each scenario has these settings:

| Setting       | Use                                                                              | Default   |
| ------------- | -------------------------------------------------------------------------------- | --------- |
| `Iterations`  | Total number of iterations, not the number for each concurrent one               | 1         |
| `Concurrency` | Number of iterations to run at the same time                                     | 1         |
| `StepDelay`   | Minimum time to wait between steps, in milliseconds                              | 0         |
| `StepJitter`  | Most random time to add to each delay, in milliseconds                           | 0         |
| `Sequence`    | Names of the steps to run, in order. Replaces the registration order and `Order` | All steps |
| `Parameters`  | Parameters for this scenario. Override the ones for all scenarios                |           |

- The example waits from 500 to 1500 ms between steps. The random part keeps the concurrent iterations from sending their requests at the same moments.
- The name of a step is its type name without `Step`. Implement `Name` to change it.

### Sources

Values are read from these sources. Later sources override earlier ones.

1. `appsettings.json`
2. `appsettings.<environment>.json`
3. User secrets
4. Environment variables, such as `Hailstorm__Host`
5. Command line

Keep API keys and passwords in user secrets or environment variables. User secrets are loaded in every environment, but the project needs a `UserSecretsId`, which `dotnet user-secrets init` adds.

### Environments

To test another environment, add a file for it, and set `Environment` to the same name:

```json
// appsettings.Staging.json
{
  "Hailstorm": {
    "Environment": "Staging",
    "Host": "https://staging.example.com"
  }
}
```

```shell
dotnet run -- -e Staging
```

The run stops with an error when the names are not the same. Otherwise, a misspelled name would test the default host.

### HTTP client

Hailstorm does not configure an HTTP client. Use `HailstormOptions.GetAddress()` for the base address, so that `--host` and `--node` work.
Call it when the client is created, as in the [quick start](#quick-start), because the command line is not applied earlier.

The address must start with `http://` or `https://`. It can have a path, such as `https://api.example.com/v1`.
Request paths are added to it when they do not start with a slash: `products`, not `/products`.

### Hosted services

`RunScenariosAsync` starts the services added with `AddHostedService` before the scenarios, and stops them after the report is written.

## Command line

```text
ShopTests [SCENARIOS] [OPTIONS]

-e, --environment <NAME>       Loads appsettings.<NAME>.json
-H, --host <URL>               Address of the API to test
-n, --node <NAME>              Configured node to test instead of the host
-i, --iterations <COUNT>       Total number of iterations for each scenario
-c, --concurrency <COUNT>      Number of iterations to run at the same time
-d, --delay <MILLISECONDS>     Minimum time to wait between steps
-j, --jitter <MILLISECONDS>    Most random time to add to each delay
-p, --parameter <NAME=VALUE>   Scenario parameter. Can be repeated
-o, --output <DIRECTORY>       Directory for the markdown report (default: TestResults)
-v, --verbose                  Logs each step and HTTP request, and the details of errors
-h, --help                     Shows the options
```

When no names are given, Hailstorm asks which scenarios to run. It runs all of them without asking when the console is not interactive,
such as on a build server or when the input or output is redirected. A single registered scenario also runs without asking.

The options apply to every scenario that runs.
With `dotnet run`, put `--` before the options:

```shell
# one scenario, with more load
dotnet run -c Release -- Browse -i 5000 -c 50

# find out why a step fails
dotnet run -- Browse -i 1 --verbose
```

### Exit code

| Exit code | Meaning                                                                       |
| --------- | ----------------------------------------------------------------------------- |
| 0         | No iteration failed. Iterations that a step ended with `Cancel` do not fail   |
| Not 0     | An iteration failed, the run was stopped, or a setting or option is not valid |

Slow responses do not fail a test. To set a limit, use the timeout of the HTTP client, or measure the time in a step and check it with `Ensure.AtMost`.

### Verbose logs

Use `--verbose` to find out why a step fails. It writes these logs to the console:

- The outcome and time of each step, with the full exception when it fails
- The method, address, and status code of each request from an `IHttpClientFactory` client
- Everything that a step writes to `context.Logger` at the `Debug` level or above

The progress bar is not shown, because each log would redraw it.
Use it with a few iterations. The logs slow down the test, so do not use it to measure performance.

## Reports

The results are written to the console and to a markdown file in `TestResults`.

| Column                   | Meaning                                                                              |
| ------------------------ | ------------------------------------------------------------------------------------ |
| `Pass`, `Fail`, `Cancel` | Number of passed, failed, and canceled results. A skipped step is not counted        |
| `/Sec`                   | Passed results per second, over the duration of the scenario. A step delay lowers it |
| `Mean`                   | Average time                                                                         |
| `P50`, `P95`, `P99`      | Percentiles. 95% of the results took the time in `P95` or less                       |
| `Min`, `Max`             | Shortest and longest time                                                            |

- Times are in milliseconds and include passed results only, because a fast failure would make the API look faster than it is.
- `Iteration` is the result of whole iterations, not the sum of the rows above it.
  The time of an iteration is the total of its steps, without the delays between them.
- `Min`, `Mean`, and `P99` are in the markdown file only, so that the table is easy to read in a narrow console.
- `HTTP requests` counts every `HttpClient` request of the test app during the scenario, including failed requests, retries, and requests to other servers.
  A step can send any number of requests, so this is not the number of steps. Requests to an in-memory test server are not counted.
- The result at the end counts the iterations of all scenarios, and names the scenarios that failed. It has no total times, because times of different scenarios cannot be combined.
- The 10 most frequent error messages and cancel reasons of each scenario are listed below its table.
- Parameters, and a user name and password in the host address, are not written to the report because they can be secrets. Error messages are.

### Add a format

Register another `IReportOutput`. It is used in addition to the console and markdown reports:

```csharp
builder.Services.AddSingleton<IReportOutput, JsonReportOutput>();

public class JsonReportOutput : IReportOutput
{
    public async Task WriteAsync(RunReport report, CancellationToken cancellationToken = default)
    {
        var results = report.Scenarios.Select(scenario => new { scenario.Name, Steps = scenario.SummarizeSteps() });

        await File.WriteAllTextAsync("results.json", JsonSerializer.Serialize(results), cancellationToken);
    }
}
```

## Sample

The [sample](https://github.com/loresoft/Hailstorm/tree/main/sample) is a shopping cart service with an acceptance test and a performance test that share their steps.
