# Apollo 11 SysML v2 model

**The files in this folder are third-party material. They are not covered by the Apache License 2.0 of SysML2.NET, but by the Mozilla Public License 2.0.** Read `LICENSE.md`, the licence file of the original, which also holds additional terms of Airbus.

| | |
|---|---|
| Work | Apollo 11 SysML v2 Model |
| Copyright | Copyright (c) 2026 AIRBUS and its affiliates |
| Authors | Philipp Helle, Gerrit Schramm |
| Source | https://github.com/airbus/apollo-11-sysml-v2 |
| Version | release 1.1.0, commit `e430b21eb271c7421911f585fb3be33f441df7db` |
| Licence | Mozilla Public License 2.0 (`MPL-2.0`) |

## What is included

| File | Origin |
|---|---|
| `LICENSE.md` and the 33 `*.sysml` files | Exact copies, in the folders of the original. Keep the copyright notices, and do not edit the files. |
| `README.md`, `.gitattributes` | Written for SysML2.NET. `.gitattributes` keeps Git from changing line endings. |

These are all the textual notation files of the model. Its documentation, diagrams and scripts are left out.

`RoundTripTestFixture` reads the files, writes them and reads them again. They are test data and are not part of any package of SysML2.NET.

`SySML2.NET.REST.Conformance.Tests/Scenarios/Data/Apollo11` holds eight files of release 1.0.0. They belong to the `elements.json` in that folder, which was made from them.
