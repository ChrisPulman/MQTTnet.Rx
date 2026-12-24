// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using MQTTnet.Rx.Toolkit.Tests.TestDoubles;
using MQTTnet.Rx.Toolkit.Views;
using NSubstitute;
using TUnit.Core.Executors;

namespace MQTTnet.Rx.Toolkit.Tests.Profiles;

/// <summary>Verifies the profile section of the connection panel.</summary>
[TestExecutor<ToolkitHeadlessExecutor>]
public sealed class ProfileSectionTests
{
    /// <summary>Checks that the section saves and selects profiles and warns before it stores secrets.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task SectionSavesAndWarnsAsync()
    {
        await using var host = new ToolkitModelHost();
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        var warning = window.FindNamed<TextBlock>("SecretsWarningTextBlock");
        await Assert.That(warning.IsVisible).IsFalse();
        window.FindNamed<CheckBox>("IncludeSecretsCheckBox").IsChecked = true;
        window.FindNamed<TextBox>("ProfileNameTextBox").Text = "Line 1";
        window.FindNamed<Button>("SaveProfileCommandButton").Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await Assert.That(warning.IsVisible).IsTrue();
        await Assert.That(window.FindNamed<ComboBox>("ProfilesComboBox").SelectedItem).IsEqualTo("Line 1");
        await Assert.That(window.FindNamed<TextBlock>("ProfileMessageTextBlock").Text).IsEqualTo("Saved 'Line 1'.");
        window.Close();
    }

    /// <summary>Checks that the file dialogs supply the path of the selected file.</summary>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task DialogsSupplySelectedFileAsync()
    {
        const string suggestion = "Line 1.json";
        await using var host = new ToolkitModelHost();
        var window = new MainWindow { ViewModel = host.Model };
        window.Show();
        var section = window.FindAll<ProfileSection>()[0];
        var pick = host.Model.Profiles.PickFile;
        await Assert.That(await pick(null)).IsNull();
        await Assert.That(await pick(suggestion)).IsNull();
        var path = Path.GetFullPath("profile.json");
        var file = Substitute.For<IStorageFile>();
        _ = file.Path.Returns(new Uri(path));
        var storage = Substitute.For<IStorageProvider>();
        _ = storage.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>()).Returns([file]);
        _ = storage.SaveFilePickerAsync(Arg.Is<FilePickerSaveOptions>(static options => options.SuggestedFileName == suggestion)).Returns(file);
        section.GetStorage = () => storage;
        await Assert.That(await pick(null)).IsEqualTo(path);
        await Assert.That(await pick(suggestion)).IsEqualTo(path);
        window.DataContext = null;
        window.Close();
    }
}
