# Release-only verification driver

These sources deliberately stay outside `Assets/` in the game checkout. They
must not be compiled into Ashen Crypt or exported with the commercial package.
Unity imports them only after this explicit preparation step in a separate URP
verification project:

```sh
python3 scripts/forge/prepare_release_verification.py /absolute/path/to/verification-project
```

Import the Memory Forge package into that project first and install the matching
Unity 6 URP package. The script copies this tree to
`Assets/ForgeReleaseVerification`, where Unity imports the runtime, editor and test assemblies.
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c6aeeffb0deeb16a0dc295ffdf19a228433d447229528dd0991cc8b2c1b7e6e5 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:62e2e0b61866728a76836e7ab3e835494a674ade60262ce2acec7d1033f2afdd -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:be6e849f46f27ce976bff7d80b39dcf572e4bb4636b40cd95f668e672b5df6fa -->

It refuses the game checkout and other copies that retain its Unity product GUID. The verification project must also be outside those checkouts, including their Assets subdirectories.

<!-- /coderabbit-ai-generated:v1 -->
It refuses a missing package or overwriting existing files with different contents.
It also reports stale C# scripts, assembly definitions and assembly references
before copying. Use a clean verification project or remove the listed files, then rerun.

<!-- /coderabbit-ai-generated:v1 -->
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5b25ee7be4ee7e3c5ba0d3e12f74f5121e860d5b10f17351a6ffa60300a5e7ea -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:76897fef4cf1c58007e06368615da0c359876111676c4f381c5f5db8c7dc7090 -->

Unity-generated metadata can stay. On repeat runs, identical staged sources stay untouched.

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:5edcc33da5ac08afa07561a4ce7f17d212b0d639f4d679ac40b2734aba611e4b -->

The checkout’s compile inputs must have distinct paths when compared without regard to case. Preparation also checks their parent directories so two differently spelled folders cannot merge into one on the verification filesystem.

Within the staging destination, existing files and folders must use the exact spelling of any matching source path or parent directory. For example, rename an existing `editor` folder to `Editor` before staging the driver.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->
<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c6fee1e67b1d68d6d7f9706cd61e27f02336327a4cb16a2a6da533949effa58a -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c35b98b344b97747323f747a7d0817f7dd838b83e730528db8541143d7f05f86 -->

The JSON receipt fingerprints every staged source. The verification project must be on a filesystem that supports hard links: the script uses them to publish complete files without overwriting a destination that appears during staging.

Keep Unity and other writers out of the verification project while staging. After publishing new compile inputs, the script scans again for unexpected compile inputs. If it finds one, it rolls back the files it just published and exits without a receipt. This scan does not lock the project.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:2f75b0906ff94d0913521f912ba1c4f1482cb1e37e1c2b9cb6ba6539868c798d -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:087b94bcdd6c27dc6486a6cd3ee84d7e0b36f28dd7602f24eb68cd56131ce275 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:408df98fd35e77d0ef8be84c10ee12708004db6067c25fb3e486b4716fee6a18 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:71a22f92ef9db46046478aff01e8681376009b5b2c2bf2db5aceeafc486a0b46 -->

<!-- coderabbit-ai-generated:v1 -->

<!-- coderabbit-ai-generated-section:v1:c170990f2ff847e886403e8c5b5fa64dff1554d8fa2dd915bd29cc8427ededb6 -->

Import the package into the verification project's own `Assets/AshenCrypt/MemoryForge` directory. Before staging and again before issuing the receipt, preparation checks the four local assembly definitions for Core, Integration, Samples and Editor. It rejects missing definitions and symbolic links along their paths. Each definition must be a JSON object whose `name` matches the name used by the driver. Imported compile inputs and their parent folders must have distinct paths when compared without regard to case. The import roots `AshenCrypt` and `MemoryForge` must also have their exact spelling, with no case aliases alongside them. Unity still needs to compile the package.

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

<!-- /coderabbit-ai-generated:v1 -->

After Unity has compiled, the actual build entry points are
`AshenCrypt.ForgeVerification.Editor.ReleaseBuilder.BuildLinuxEvidence` and
`AshenCrypt.ForgeVerification.Editor.ReleaseBuilder.BuildAndroidExample`.
Set `FORGE_PLAYER_OUTPUT` to the Linux executable path or `FORGE_ANDROID_OUTPUT`
to the APK path. Run `ConfigureAndAuthor` first to author the included demo scene
and URP settings. Set `FORGE_EVIDENCE_DIR` when executing the verification player.
`PlayerEvidence` is a verification driver, not shipped example behavior; a build
or automated fixture is not a physical-device test.

The verification-only PlayMode tests cover preservation of an existing preference
before a snapshot and restoration after actual evidence-file writes fail. They
are excluded from the exported commercial package. The exported sample has its
own rendering, save/load and sight-material regressions.
