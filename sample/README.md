# Shopping cart sample

A small web service, and a console app that tests it with Hailstorm.

| Project                                      | Use                                                                      |
| -------------------------------------------- | ------------------------------------------------------------------------ |
| [Shopping.Service](Shopping.Service)         | Minimal API with API key support. It keeps its data in memory            |
| [Shopping.Performance](Shopping.Performance) | An acceptance test and a performance test that share most of their steps |

## Run

You need the .NET 11 SDK. Run the commands from the root of the repository.

1. Start the service. It listens on `http://localhost:5080`:

   ```shell
   dotnet run --project sample/Shopping.Service -c Release
   ```

2. Run the tests from another terminal, and select `All scenarios` when asked:

   ```shell
   dotnet run --project sample/Shopping.Performance -c Release
   ```

The results are shown in the console and written to a markdown file in `TestResults`.

### More examples

Each line replaces step 2:

```shell
# the acceptance test, with a log of each step and request
dotnet run --project sample/Shopping.Performance -- Acceptance --verbose

# more load, and fewer customers who leave
dotnet run --project sample/Shopping.Performance -c Release -- Performance -i 5000 -c 50 -p AbandonPercent=10

# the most load, without waits between the steps
dotnet run --project sample/Shopping.Performance -c Release -- Performance -i 20000 -c 50 --delay 0 --jitter 0
```

The [Hailstorm README](../README.md#command-line) describes all options and the [columns of the report](../README.md#reports).

## Scenarios

| Scenario      | Question                | Iterations | Concurrency | Delay between steps |
| ------------- | ----------------------- | ---------: | ----------: | ------------------- |
| `Acceptance`  | Is the service correct? |          1 |           1 | None                |
| `Performance` | Is the service fast?    |       1000 |          20 | 10 to 20 ms         |

| Step                  | `Acceptance` | `Performance` | What it does                                                         |
| --------------------- | :----------: | :-----------: | -------------------------------------------------------------------- |
| `RejectMissingKey`    |      ✓       |               | Expects 401 without an API key                                       |
| `BrowseProducts`      |      ✓       |       ✓       | Gets the products                                                    |
| `ViewProduct`         |              |       ✓       | Gets a random product                                                |
| `CreateCart`          |      ✓       |       ✓       | Creates an empty cart                                                |
| `RejectEmptyCheckout` |      ✓       |               | Expects 409 for a cart without items                                 |
| `RejectInvalidItem`   |      ✓       |               | Expects 400 for a quantity of 0, and 404 for an unknown product      |
| `AddItems`            |      ✓       |       ✓       | Adds random products                                                 |
| `UpdateItem`          |      ✓       |               | Changes a quantity                                                   |
| `RemoveItem`          |      ✓       |               | Removes a product                                                    |
| `ViewCart`            |      ✓       |       ✓       | Gets the cart                                                        |
| `AbandonCart`         |              |       ✓       | Ends the iteration for some customers. They are reported as canceled |
| `Checkout`            |      ✓       |       ✓       | Orders the cart                                                      |
| `ConfirmOrder`        |      ✓       |               | Gets the order, and expects 404 for a second checkout                |

The steps that receive a cart or an order check its items and total, in the performance test too.

Change these parameters in `appsettings.json` or with `-p`:

| Parameter        | Scenario      | Use                                                     |
| ---------------- | ------------- | ------------------------------------------------------- |
| `Items`          | Both          | Number of products to add. `Acceptance` needs 2 or more |
| `AbandonPercent` | `Performance` | Percentage of customers who leave before the checkout   |

## Read the code

Start with these files in `Shopping.Performance`:

1. [Program.cs](Shopping.Performance/Program.cs) registers the HTTP clients, the scenarios, and their steps
2. [appsettings.json](Shopping.Performance/appsettings.json) has the address, the load, and the parameters
3. [AddItemsStep.cs](Shopping.Performance/Steps/AddItemsStep.cs) is a step that uses a parameter, random data, and the state
4. [CartState.cs](Shopping.Performance/CartState.cs) keeps what the cart should contain, and compares it with the responses

## Service

| Endpoint                               | API key | Use                               |
| -------------------------------------- | ------- | --------------------------------- |
| `GET /products?category=`              | No      | Lists the products                |
| `GET /products/{id}`                   | No      | Gets a product                    |
| `POST /carts`                          | Yes     | Creates an empty cart             |
| `GET /carts/{id}`                      | Yes     | Gets a cart                       |
| `DELETE /carts/{id}`                   | Yes     | Deletes a cart                    |
| `POST /carts/{id}/items`               | Yes     | Adds a product, or more of it     |
| `PUT /carts/{id}/items/{productId}`    | Yes     | Changes the quantity of a product |
| `DELETE /carts/{id}/items/{productId}` | Yes     | Removes a product                 |
| `POST /carts/{id}/checkout`            | Yes     | Replaces the cart with an order   |
| `GET /orders/{id}`                     | Yes     | Gets an order                     |

Call them from your editor with [Shopping.http](Shopping.Service/Shopping.http).

### API key

[AspNetCore.SecurityKey](https://github.com/loresoft/AspNetCore.SecurityKey) checks the key in the `X-API-KEY` header.
The service reads the valid keys from its `SecurityKey` setting, and the tests send the key in their `ApiKey` setting.

Both `appsettings.json` files contain the same sample key. Do not put a real key there. To test another server, use user secrets:

```shell
dotnet user-secrets set ApiKey <key> --project sample/Shopping.Performance
```
