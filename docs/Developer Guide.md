# **Developer Guide**

This guide covers setting up, building, testing, and contributing to AnotherHabitTracker.

## **Technology Stack**

* **.NET 10** – Application framework.  
* **Avalonia UI 12.1.3** – Cross-platform desktop UI.  
* **CommunityToolkit.Mvvm** – MVVM implementation.  
* **Microsoft.Extensions.DependencyInjection** – Dependency injection.  
* **xUnit** – Automated testing.

## **Prerequisites**

* [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)  
* An IDE such as [Visual Studio](https://visualstudio.microsoft.com/), [JetBrains Rider](https://www.jetbrains.com/rider/), or [Visual Studio Code](https://code.visualstudio.com/).

## **Getting Started**

Clone the repository using `git clone https://github.com/Chris-Dev0/AnotherHabitTracker.git`, then navigate into the project directory with `cd AnotherHabitTracker`.

Restore dependencies and build the application using `dotnet restore` and `dotnet build`.

Run the application using `dotnet run`.

## **Project Structure**

* `AnotherHabitTracker/`  
  * `Assets/` – Application resources.  
  * `Models/` – Data models.  
  * `Services/` – Application services.  
  * `ViewModels/` – MVVM presentation logic.  
  * `Views/` – Avalonia UI and XAML.  
  * `AnotherHabitTracker.csproj` – Main project configuration.  
* `AnotherHabitTracker.Tests/`  
  * `MainViewModelTests.cs` – MainViewModel automated tests.

The application follows the **Model-View-ViewModel (MVVM)** pattern. ViewModels handle presentation logic, Views define the interface, and Services handle application-level operations such as JSON persistence.

## **Testing**

The project uses **xUnit** for automated testing.

The test project targets .NET 10 and uses the following packages:

* `xunit` 2.9.3  
* `Microsoft.NET.Test.Sdk` 17.14.1  
* `xunit.runner.visualstudio` 3.1.4  
* `coverlet.collector` 6.0.4

Tests are located in `AnotherHabitTracker.Tests/`.

### **Running Tests**

From the repository root, run `dotnet test AnotherHabitTracker.slnx`.

### **Current Test Coverage**

`MainViewModelTests` covers the following functionality:

| Test | Description |
| ----- | ----- |
| TC01 | Adding a valid habit, trimming its name, and verifying initial state. |
| TC02 | Rejecting empty and whitespace-only habit names. |
| TC03 | Rejecting names longer than 60 characters. |
| TC04 | Allowing duplicate names while maintaining unique habit IDs. |
| TC05 | Requiring a selection before completing or deleting a habit. |
| TC06 | Toggling today's completion status. |
| TC07 | Deleting a habit and its associated completion records. |
| TC08 | Restoring habits and completion status after restarting. |
| TC09 | Handling a missing data file and saving new habits. |

### **Test Isolation**

Tests use a temporary JSON file for data storage rather than modifying the user's actual application data.

Each test creates its own temporary directory, allowing tests to run independently without interfering with existing user data. Temporary files are removed when the test finishes.

## **Avalonia Documentation**

Useful resources when working on the application's interface:

* [Avalonia Documentation](https://docs.avaloniaui.net/)  
* [Avalonia Controls](https://docs.avaloniaui.net/docs/reference/controls/)  
* [Data Binding](https://docs.avaloniaui.net/docs/concepts/data-binding/)  
* [Styling](https://docs.avaloniaui.net/docs/concepts/styles/)  
* [MVVM](https://docs.avaloniaui.net/docs/concepts/the-mvvm-pattern/)  
* [Avalonia Headless Testing with xUnit](https://docs.avaloniaui.net/docs/testing/headless-xunit)  
* [Avalonia Testing Documentation](https://docs.avaloniaui.net/docs/testing/)

Additional resources:

* [.NET Documentation](https://learn.microsoft.com/en-us/dotnet/)  
* [CommunityToolkit.Mvvm](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/)  
* [.NET Dependency Injection](https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection)

## **Publishing**

The application can be published for different platforms using the .NET CLI.

Examples:

* **Windows x64:** `dotnet publish -c Release -r win-x64 --self-contained true`  
* **Linux x64:** `dotnet publish -c Release -r linux-x64 --self-contained true`  
* **macOS Apple Silicon:** `dotnet publish -c Release -r osx-arm64 --self-contained true`

