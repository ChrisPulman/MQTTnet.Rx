#!/usr/bin/env dotnet
// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Exercises the client, server and RPC libraries against a loopback broker. Publish it to prove that they work as native code:
//   dotnet publish src/eng/aot-smoke.cs --output artifacts/aot-smoke
//   ./artifacts/aot-smoke/aot-smoke
#:project ../MQTTnet.Rx.Client/MQTTnet.Rx.Client.csproj
#:project ../MQTTnet.Rx.Server/MQTTnet.Rx.Server.csproj
#:project ../MQTTnet.Rx.Extensions.Rpc/MQTTnet.Rx.Extensions.Rpc.csproj
#:project ../MQTTnet.Rx.Extensions.TopicTemplate/MQTTnet.Rx.Extensions.TopicTemplate.csproj
#:include shared/AotSmokeTest.cs
#:include shared/ScriptException.cs

using MQTTnet.Rx.Engineering;

return await ScriptException.GuardAsync(static () => AotSmokeTest.RunAsync(Console.Out));
