# Hl7.Cql.Compiler

A support package for HL7.Cql that translates ELM into a typed intermediate representation (IR) of C# code constructs.

## Overview

This package provides the compilation infrastructure that converts ELM (Expression Logical Model) representations into a typed IR. It serves as the bridge between the logical CQL expressions and `Hl7.Cql.CodeGeneration.NET`, which prints the IR as C# source code that is later compiled into a .NET assembly.

## Key Features

- **ELM to Typed IR**: Converts ELM JSON into a small set of typed IR nodes (carrying `System.Type`) that model C# code constructs
- **Hand-off to Code Generation**: The typed IR it produces is printed as human-readable C# by `Hl7.Cql.CodeGeneration.NET`
- **Operator Binding**: Maps CQL operators to their .NET runtime implementations
- **Code Builder Context**: `CodeBuilderContext` manages compilation state and dependencies

## Usage

This package is primarily used by `Hl7.Cql.CodeGeneration.NET` and the tools built on it, such as the CQL packager, to transform CQL logic into executable .NET code.

## Dependencies

- **Hl7.Cql.Model**: CQL model definitions
- **Hl7.Cql.Runtime**: Runtime execution components
- **Hl7.Cql.Elm**: ELM model definitions
- **Microsoft.Extensions.Logging.Abstractions**: Logging framework support
- **Microsoft.Extensions.Logging.Debug**: Debug-output logging provider

## Further Reading

This package is part of the [Firely CQL SDK](https://github.com/FirelyTeam/firely-cql-sdk). For getting started, release notes, and contribution guidelines, see the [main README](../../../README.md).