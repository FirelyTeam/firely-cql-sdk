/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CodeGeneration.NET;

namespace CoreTests;

[TestClass]
public class DeterministicIdGeneratorTests
{
    [TestMethod]
    public void GenerateCacheKey_KeepsTheKeyFormat()
    {
        // Generated C# holds these keys as constants; a change to the hashed text changes every generated library.
        var key = new DeterministicIdGenerator().GenerateCacheKey("TestLibrary-1.0.0", "TestDefinition");

        Assert.AreEqual(-4144755718462227116L, key);
    }

    [TestMethod]
    public void GenerateCacheKey_WithSameInputs_ShouldReturnDeterministicKeys()
    {
        // Arrange
        var generator1 = new DeterministicIdGenerator();
        var generator2 = new DeterministicIdGenerator();
        var libraryIdentifier = "TestLibrary-1.0.0";
        var definitionName = "TestDefinition";

        // Act
        var key1 = generator1.GenerateCacheKey(libraryIdentifier, definitionName);
        var key2 = generator2.GenerateCacheKey(libraryIdentifier, definitionName);

        // Assert - Same inputs should produce identical keys
        Assert.AreEqual(key1, key2, "Same inputs should produce identical keys");
    }

    [TestMethod]
    public void GenerateCacheKey_WithSameInputs_ShouldIncrementVersion()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();
        var libraryIdentifier = "TestLibrary-1.0.0";
        var definitionName = "TestDefinition";

        // Act
        var key1 = generator.GenerateCacheKey(libraryIdentifier, definitionName);
        var key2 = generator.GenerateCacheKey(libraryIdentifier, definitionName);
        var key3 = generator.GenerateCacheKey(libraryIdentifier, definitionName);

        // Assert - Multiple calls should produce different keys (different versions)
        Assert.AreNotEqual(key1, key2, "Second call should produce different key (version 1)");
        Assert.AreNotEqual(key2, key3, "Third call should produce different key (version 2)");
        Assert.AreNotEqual(key1, key3, "First and third keys should be different");
    }

    [TestMethod]
    public void GenerateCacheKey_WithDifferentLibraries_ShouldReturnDifferentKeys()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();
        var definitionName = "TestDefinition";

        // Act
        var key1 = generator.GenerateCacheKey("Library1-1.0.0", definitionName);
        var key2 = generator.GenerateCacheKey("Library2-1.0.0", definitionName);

        // Assert
        Assert.AreNotEqual(key1, key2, "Different libraries should generate different keys");
    }

    [TestMethod]
    public void GenerateCacheKey_WithDifferentDefinitions_ShouldReturnDifferentKeys()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();
        var libraryIdentifier = "TestLibrary-1.0.0";

        // Act
        var key1 = generator.GenerateCacheKey(libraryIdentifier, "Definition1");
        var key2 = generator.GenerateCacheKey(libraryIdentifier, "Definition2");

        // Assert
        Assert.AreNotEqual(key1, key2, "Different definitions should generate different keys");
    }

    [TestMethod]
    public void GenerateCacheKey_WithDifferentVersions_ShouldReturnDifferentKeys()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();
        var definitionName = "TestDefinition";

        // Act
        var key1 = generator.GenerateCacheKey("TestLibrary-1.0.0", definitionName);
        var key2 = generator.GenerateCacheKey("TestLibrary-2.0.0", definitionName);

        // Assert
        Assert.AreNotEqual(key1, key2, "Different versions should generate different keys");
    }

    [TestMethod]
    public void GenerateCacheKey_ShouldReturnNonZeroKey()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();

        // Act
        var key = generator.GenerateCacheKey("TestLibrary-1.0.0", "TestDefinition");

        // Assert
        Assert.AreNotEqual(0L, key, "Generated key should not be zero");
    }

    [TestMethod]
    public void GenerateCacheKey_WithEmptyStrings_ShouldGenerateValidKey()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();

        // Act
        var key = generator.GenerateCacheKey("", "");

        // Assert
        Assert.AreNotEqual(0L, key, "Should generate valid key even with empty strings");
    }

    [TestMethod]
    public void GenerateCacheKey_WithSpecialCharacters_ShouldGenerateValidKey()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();

        // Act
        var key1 = generator.GenerateCacheKey("Library-1.0.0", "Definition@#$%");
        var key2 = generator.GenerateCacheKey("Library-1.0.0", "Definition!&*()");

        // Assert
        Assert.AreNotEqual(0L, key1, "Should generate valid key with special characters");
        Assert.AreNotEqual(0L, key2, "Should generate valid key with special characters");
        Assert.AreNotEqual(key1, key2, "Different special characters should generate different keys");
    }

    [TestMethod]
    public void GenerateCacheKey_WithLongStrings_ShouldGenerateValidKey()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();
        var longLibrary = new string('A', 1000);
        var longDefinition = new string('B', 1000);

        // Act
        var key = generator.GenerateCacheKey(longLibrary, longDefinition);

        // Assert
        Assert.AreNotEqual(0L, key, "Should generate valid key with long strings");
    }

    [TestMethod]
    public void GenerateCacheKey_WithUnicodeCharacters_ShouldGenerateValidKey()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();

        // Act
        var key1 = generator.GenerateCacheKey("Library-1.0.0", "测试定义");
        var key2 = generator.GenerateCacheKey("Library-1.0.0", "テスト定義");

        // Assert
        Assert.AreNotEqual(0L, key1, "Should generate valid key with Chinese characters");
        Assert.AreNotEqual(0L, key2, "Should generate valid key with Japanese characters");
        Assert.AreNotEqual(key1, key2, "Different unicode strings should generate different keys");
    }

    [TestMethod]
    public void GenerateCacheKey_ParallelGeneration_ShouldGenerateUniqueKeysForDifferentInputs()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();
        var keys = new System.Collections.Concurrent.ConcurrentBag<long>();

        // Act - Generate many keys in parallel
        Parallel.For(0, 100, i =>
        {
            var key = generator.GenerateCacheKey($"Library-{i}", $"Definition-{i}");
            keys.Add(key);
        });

        // Assert - All keys should be unique
        var uniqueKeys = keys.Distinct().ToList();
        Assert.AreEqual(100, uniqueKeys.Count, "All parallel generated keys should be unique");
    }

    [TestMethod]
    public void GenerateCacheKey_MultipleCalls_ShouldBeThreadSafe()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();
        var keys = new System.Collections.Concurrent.ConcurrentBag<long>();
        var libraryIdentifier = "TestLibrary-1.0.0";
        var definitionName = "TestDefinition";

        // Act - Generate same key multiple times in parallel
        Parallel.For(0, 100, i =>
        {
            var key = generator.GenerateCacheKey(libraryIdentifier, definitionName);
            keys.Add(key);
        });

        // Assert - All keys should be unique (different versions)
        var uniqueKeys = keys.Distinct().ToList();
        Assert.AreEqual(100, uniqueKeys.Count, "All keys should be unique due to version increment");
    }

    [TestMethod]
    public void GenerateCacheKey_Deterministic_SameInputs()
    {
        // Arrange
        var generator1 = new DeterministicIdGenerator();
        var generator2 = new DeterministicIdGenerator();

        // Act
        var key1_1 = generator1.GenerateCacheKey("Lib-1.0.0", "Def1");
        var key2_1 = generator2.GenerateCacheKey("Lib-1.0.0", "Def1");

        // Assert - First call from each generator should produce same key
        Assert.AreEqual(key1_1, key2_1, "Deterministic: same inputs should produce same keys");
    }

    [TestMethod]
    public void GenerateCacheKey_SHA256_ProducesDifferentKeysForSlightlyDifferentInputs()
    {
        // Arrange
        var generator = new DeterministicIdGenerator();

        // Act
        var key1 = generator.GenerateCacheKey("TestLibrary-1.0.0", "TestDefinition");
        var key2 = generator.GenerateCacheKey("TestLibrary-1.0.1", "TestDefinition"); // Tiny version change

        // Assert - SHA256 should produce very different outputs for similar inputs
        Assert.AreNotEqual(key1, key2, "SHA256 should produce different keys for slightly different inputs");
    }
}
