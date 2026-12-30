# Code Protection for Unity

An open, do it yourself toolkit that adds several layers of protection to a Unity game. You own all of the code and can change it however you like. It is a starting point you control, not a magic shield, so please read the honest limits near the end before you rely on it.

Released under the MIT license. See the LICENSE file inside the CodeProtection folder.

## What it does

Six features, each with its own switch in the panel:

1. String Obfuscation. Encrypts the text in your compiled game with AES 256, so a decompiler shows scrambled bytes instead of readable links, keys and messages. The real text is rebuilt at runtime and cached, so the game behaves the same and stays fast.
2. Add Random Code. Adds harmless junk methods and hides never taken calls to them, so the code is noisier and slower to read. Nothing extra ever runs.
3. AI Confusion. Plants believable but fake classes and methods so an AI reading the decompiled code is led to wrong conclusions.
4. AI Maze. Builds a dense web of fake methods that call each other in loops, so an AI tracing the code goes in circles and burns through its budget. Nothing in it runs.
5. Code Integrity Check. Hashes the important files at build time and checks them at startup. If a file was changed, the game can close.
6. Encrypt global-metadata.dat. Scrambles the IL2CPP metadata file with AES 256 so on disk rippers cannot read it, and unscrambles it in memory as the game starts. This one is one click now, with no manual C++ work.

## Requirements

* Unity 6 (6000.x). Older versions may work but this was built and tested on Unity 6.
* The Mono.Cecil package for String Obfuscation and Add Random Code. Install it once from Window > Package Manager, press plus, choose Install package by name, and enter `com.unity.nuget.mono-cecil`. If you only use the integrity check and metadata encryption you can skip it.

## Install

1. If you want String Obfuscation or Add Random Code, install `com.unity.nuget.mono-cecil`.
2. Copy the `CodeProtection` folder anywhere inside your project Assets folder. The tool finds itself.
3. Open the panel at Tools > Code Protection.
4. Turn on the features you want and press Save. Let Unity finish compiling.
5. Build your game as usual. The features run on their own during the build.

Handled for you:

* Works on both Mono and IL2CPP. The compile time features run before IL2CPP turns your code into C++.
* Keys are made for you on first open, for the integrity check, the metadata encryption and the string encryption. You never ship a guessable default.
* The settings file is created for you and never ends up inside your build.

Put your project under version control and test on a throwaway build first, so any change is one click to undo.

## Rolling keys

If a key ever leaks, or you just want each update to use fresh keys, the panel has buttons:

* Roll encryption key, in the metadata section, makes a new AES key for the metadata file.
* Roll string obfuscation key, in the string section, makes a new key for the string encryption and reshuffles how it is stored.
* Rotate markers rolls all the random names the tool uses, plus the integrity secret.

Build again after rolling. Only new builds use the new keys, so anything already shipped keeps the key it was built with. Neither key is stored as one block. The string key in the game and the metadata key inside the engine patch are both split into pieces, mixed in with fake keys, and put back together only when needed, and rolling reshuffles that whole layout. That makes it much harder to write a tool that grabs a key automatically from every update.

## Using each feature

### String Obfuscation
Turn it on, choose what to process (tag classes with `[Protect]`, or turn on Force to process everything except excluded namespaces), set Min string length if you want to skip very short text, press Save and build. Put `[CodeProtection.DoNotProtect]` on code that compares strings by reference or relies on interning. Normal comparisons and reflection by name keep working because the text comes back identical.

### Add Random Code
Turn it on and choose what to process the same way. Junk methods per type sets how many junk methods each class gets. Inject dead branch calls adds the never taken call into your real methods. Exclude namespaces is a comma separated list that is always skipped. Press Save and build. Tag the logic worth hiding, like licensing, anti cheat, scoring and purchase checks.

### AI Confusion
Turn it on, set how many decoy classes and methods you want, choose what they attach to (Force, or at least one `[Protect]` class so they survive IL2CPP stripping), press Save and build.

### AI Maze
Turn it on and set the number of nodes and calls per node. More nodes means more confusion for an AI but a larger build, so keep it modest to avoid long compile times. Press Save and build.

### Code Integrity Check
Turn it on. Set Quit on tamper on for a real release, or off while testing so it only logs. Press Save, wait for Unity to finish compiling, then build. Watch the Console for a line saying the integrity manifest was written. By default it checks `Assembly-CSharp.dll`, `Assembly-CSharp-firstpass.dll` and `global-metadata.dat`, whichever exist. It is standalone only and is safe to leave on even when off, since with no manifest it does nothing.

### Encrypt global-metadata.dat
Make sure your build is IL2CPP (Player Settings > Other Settings > Scripting Backend); on Mono this does nothing. Turn it on, press Save and build. The key is already made for you, there is no passphrase to type and no C++ to edit. The tool scrambles the metadata file in the finished build and adds matching code to the engine so it unscrambles in memory at startup. The engine file is edited only during the build and put back right after, so your Unity install is left as it was. Standalone and iOS are handled. Android stores the file compressed inside the package, which needs repacking and is not handled here. If a future Unity version changes the engine source so the patch cannot be applied safely, the tool skips it rather than risk a broken build.

## Keys

* The metadata key and the string key are made for you, used only in builds, and can be rolled from the panel.
* The integrity secret is made for you and kept in sync when you press Save. It is stored masked, so a simple strings scan of the build does not reveal it.

Keep all of these out of public source control.

## Recommended setup

* Mono standalone: String Obfuscation, Add Random Code, AI Confusion, AI Maze and Code Integrity Check. The metadata feature is IL2CPP only, so leave it off.
* IL2CPP standalone: all of the above work, plus Encrypt global-metadata.dat. For AI Confusion and Add Random Code, turn on Force or tag a class with `[Protect]` so the injected code survives stripping.

## Honest limits

Everything here runs on the player machine, so treat it as raising effort, not as a wall.

* This is obfuscation, not security. Every key and all injected code ship inside the game. A determined attacker with the right tools will get through. The realistic goal is to stop casual ripping and raise the effort. No client side scheme, free or paid, does more.
* String Obfuscation stops a casual decompile from showing your text. Someone who runs or traces the game can still recover it, because the decoder ships with the game. Splitting the key and adding fake keys mainly slows down automated tools, and rolling the key forces them to start over each update.
* Add Random Code and the two AI features slow people and AI down. A careful human, or a tool that prunes never taken branches, can still clean a lot of it up.
* Code Integrity Check stops casual file edits. It does not stop someone who extracts the secret and re signs the manifest.
* Encrypt global-metadata.dat stops on disk rippers that read the raw file. It does not stop a memory dump, since the file is decrypted in memory before use. The key is not kept as one block in the engine patch. It is split and mixed with fake keys, and rolling reshuffles it, so an automated tool cannot simply read it out.
* Anything that truly must not be cheated or pirated belongs on a server you control.

## Troubleshooting

* A feature did nothing. Either no class has `[Protect]` and Force is off, or you did not press Save after turning it on, or you are looking at an editor or play mode run. The features only run for player builds.
* Mono.Cecil errors. Install `com.unity.nuget.mono-cecil` and make sure the `Unity.CodeProtection.CodeGen` assembly is set to Editor only. See `Editor/Mono.Cecil_fallback.txt`.
* Integrity check never triggers. Confirm the Console printed that the manifest was written, and that it exists under StreamingAssets in the build. In the editor the verifier is off on purpose.
* The game crashes on startup after turning on metadata encryption. Turn it off, rebuild and confirm it boots, then report it. On Windows the crash log is at `%USERPROFILE%\AppData\LocalLow\<CompanyName>\<ProductName>\Player.log`.

## File map

```
CodeProtection/
  LICENSE.md
  CodeProtection.asmdef
  CodeGen/
    CpAes.cs                      AES used to unlock strings at runtime
    StringVault.cs                runtime string decoder with caching
    StringKey.generated.cs        the string key, split and mixed with fakes
    CodeProtectionAes.cs          AES helper used at build time
    ProtectionAttributes.cs       Protect and DoNotProtect
    ProtectionSettings.cs         settings data
    IntegrityManifest.cs          manifest model and hashing helpers
    IntegritySecret.generated.cs  baked signing secret, masked
    CodeIntegrityVerifier.cs      runtime startup check
  Editor/
    CodeProtection.Editor.asmdef
    ProtectionPanel.cs              Tools > Code Protection window
    ProtectionSettingsEditor.cs     settings, key and marker generation, config writer
    MetadataBuildPostProcessor.cs   post build metadata encrypt and integrity
    MetadataNativePatcher.cs        patches and restores the engine file during a build
    RandomCodeInjector.cs           empty, logic moved to the ILPostProcessor
    Mono.Cecil_fallback.txt         notes on the compile time assembly setup
  ILPostProcessor/
    CodeProtection.CodeGen.asmdef
    ProtectionILPostProcessor.cs    add random code and string obfuscation
    ProtectionConfig.generated.cs   settings baked in for the obfuscator
  Native/
    cp_metadata_aes.txt   AES code added to the engine
    cp_load_func.txt      replacement metadata load function
    cp_unload_func.txt    replacement metadata unload function
```
![Architecture Diagram](diagram.png)