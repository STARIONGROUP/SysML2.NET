# Apollo 11 SysML v2 model (excerpt)

**The files in this folder are third-party material. They are not covered by the Apache License 2.0 of SysML2.NET, but by the Mozilla Public License 2.0.** Read `LICENSE.md`, the licence file of the original, which also holds additional terms of Airbus.

| | |
|---|---|
| Work | Apollo 11 SysML v2 Model |
| Copyright | Copyright (c) 2026 AIRBUS and its affiliates |
| Authors | Philipp Helle, Gerrit Schramm |
| Source | https://github.com/airbus/apollo-11-sysml-v2 |
| Version | release 1.0.0, commit `ab921aeb7d41e5e498481326a62cc8eb92868dad` |
| Licence | Mozilla Public License 2.0 (`MPL-2.0`) |

## What is included

| File | Origin |
|---|---|
| `LICENSE.md` and the eight `*.sysml` files | Exact copies. The folders of the original are left out. Keep the copyright notices, and do not edit the files. |
| `elements.json` | Derived from the eight `*.sysml` files, and therefore also under `MPL-2.0`. The `*.sysml` files are its source form. |
| `README.md`, `.gitattributes` | Written for SysML2.NET. `.gitattributes` keeps Git from changing line endings. |

The excerpt holds the packages that depend only on each other and on the standard libraries. The other packages of the model are left out, because not every server can import them.

## How `elements.json` was made

The `*.sysml` files were imported into Eclipse SysON v2026.11.0, in the order of `ApolloModel.Paths`, and the file holds the answer of `GET /projects/{projectId}/commits/{commitId}/elements`, one element per line. It is needed for servers that cannot import textual notation.

The file is test data, not a reference. SysON left some values empty that the metamodel makes mandatory, such as `result` of an expression whose function is in a library. `ApolloModel.UnderivedProperties` names them.
