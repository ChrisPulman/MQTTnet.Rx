// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
#if REACTIVE_SHIM
using MQTTnet.Rx.Modbus.Reactive;
#else
using MQTTnet.Rx.Modbus;
#endif
using MQTTnet.Rx.Client.Tests.Helpers;
#if REACTIVE_SHIM
using ModbusCreate = MQTTnet.Rx.Modbus.Reactive.Create;
#else
using ModbusCreate = MQTTnet.Rx.Modbus.Create;
#endif

namespace MQTTnet.Rx.Client.Tests;

/// <summary>Verifies the JSON helpers of the Modbus bridge.</summary>
public sealed class ModbusSerializationTests
{
    /// <summary>The JSON text of <see cref="Recipe"/>.</summary>
    private const string RecipeJson = """{"Name":"Mix","Steps":[1,2]}""";

    /// <summary>A value whose type is defined by an application.</summary>
    private static readonly RecipeValue Recipe = new("Mix", [1, 2]);

    /// <summary>Verifies that values round-trip with generated metadata.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task GeneratedMetadata_RoundTripsApplicationTypesAsync()
    {
        var typeInfo = RecipeJsonContext.Default.RecipeValue;

        await Assert.That(Recipe.Serialize(typeInfo)).IsEqualTo(RecipeJson);
        await Assert.That(ModbusCreate.Serialize(Recipe, typeInfo)).IsEqualTo(RecipeJson);
        await Assert.That(RecipeJson.DeSerialize(typeInfo)!.Steps).IsEquivalentTo(Recipe.Steps);
        await Assert.That(ModbusCreate.DeSerialize(RecipeJson, typeInfo)!.Name).IsEqualTo(Recipe.Name);
    }

    /// <summary>Verifies that generated metadata and reflection produce the same JSON.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task GeneratedMetadata_KeepsReflectionPayloadAsync()
    {
        var typeInfo = RecipeJsonContext.Default.RecipeValue;

        await Assert.That(Recipe.Serialize(typeInfo)).IsEqualTo(Recipe.Serialize());
        await Assert.That(((RecipeValue?)null).Serialize(typeInfo)).IsEqualTo("null");
    }

    /// <summary>Verifies that only the overloads without metadata warn in trimmed applications.</summary>
    /// <returns>A task that represents the asynchronous test.</returns>
    [Test]
    public async Task ReflectionOverloads_AreAnnotatedAsync()
    {
        foreach (var method in typeof(ModbusCreate).GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (method.Name is not (nameof(ModbusCreate.Serialize) or nameof(ModbusCreate.DeSerialize)))
            {
                continue;
            }

            var usesReflection = !method.GetParameters()[^1].ParameterType.Name.StartsWith("JsonTypeInfo", StringComparison.Ordinal);
            await Assert.That(method.IsDefined(typeof(RequiresUnreferencedCodeAttribute))).IsEqualTo(usesReflection);
            await Assert.That(method.IsDefined(typeof(RequiresDynamicCodeAttribute))).IsEqualTo(usesReflection);
        }
    }
}
