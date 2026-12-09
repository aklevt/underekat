using System.Reflection;
using NetArchTest.Rules;
using NUnit.Framework;

namespace UnderEkat.Api.Tests;

/// <summary>
/// Проверяет, что ddd-слои (каталоги в проекте) зависят друг от друга только в разрешенном направлении
/// Тест из слоя X не должен зависеть от слоя Y 
/// </summary>
public class ArchitectureTests
{
    private const string Root = "UnderEkat.Api";
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    [TestCase("Domain", "Application")]
    [TestCase("Domain", "Infrastructure")]
    [TestCase("Domain", "Contracts")]
    [TestCase("Domain", "Controllers")]
    [TestCase("Application", "Infrastructure")]
    [TestCase("Application", "Controllers")]
    [TestCase("Infrastructure", "Controllers")]
    [TestCase("Controllers", "Infrastructure"), Ignore("В процессе рефакторинга")]
    public void test_Layer_ForbiddenDependency(string layer, string forbidden)
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace($"{Root}.{layer}")
            .ShouldNot().HaveDependencyOn($"{Root}.{forbidden}")
            .GetResult();

        var failing = string.Join(", ", result.FailingTypeNames ?? []);
        Assert.That(result.IsSuccessful, Is.True, $"{layer} depends on {forbidden}: {failing}");
    }
}