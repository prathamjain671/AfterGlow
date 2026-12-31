# Third-party notices

AfterGlow's own code is under the [MIT License](LICENSE). It uses the components below, which keep their own licenses.

## Included in the released EXE

| Component | Version | Copyright | License |
|---|---|---|---|
| [NAudio.Wasapi and NAudio.Core](https://github.com/naudio/NAudio) | 3.4.0 | © Mark Heath 2026 | MIT, text below |
| [YamlDotNet](https://github.com/aaubry/YamlDotNet) | 18.1.2 | Copyright (c) Antoine Aubry and contributors | MIT, text below |
| [System.Numerics.Tensors](https://github.com/dotnet/runtime) | 9.0.0 | © Microsoft Corporation. All rights reserved. | MIT, text below, plus its [third-party notices](licenses/system-numerics-tensors-THIRD-PARTY-NOTICES.txt) |
| [.NET runtime](https://github.com/dotnet/runtime) | 10.0.16 | Copyright (c) .NET Foundation and Contributors | [MIT](licenses/dotnet-runtime-LICENSE.txt), plus its [third-party notices](licenses/dotnet-runtime-THIRD-PARTY-NOTICES.txt) |
| [Windows Desktop runtime (WPF and Windows Forms)](https://github.com/dotnet/wpf) | 10.0.16 | Copyright (c) .NET Foundation and Contributors | [MIT](licenses/windows-desktop-LICENSE.txt) |
| Windows SDK projections for .NET (`Microsoft.Windows.SDK.NET.Ref`) | 10.0.19041.57 | © Microsoft Corporation. All rights reserved. | [Windows SDK license](https://aka.ms/WinSDKLicenseURL) |

## Used only to build and test

Microsoft.NET.Test.Sdk 17.14.1, xUnit 2.9.3 and xunit.runner.visualstudio 3.1.5. NuGet downloads them. They are not part of the released app.

## Not included

- **Fonts** come from your Windows installation.
- **ASUS Aura SDK** is used only when it is already installed on your PC. No ASUS files are in this repository or the release.
- **Lyrics and album covers** come from your player and the services in [PRIVACY.md](PRIVACY.md). They belong to their owners. None are in this repository or the release. The sample song, artwork and words in the demo were made for AfterGlow.

## MIT license text

This applies to NAudio, YamlDotNet and System.Numerics.Tensors, with the copyright notices listed above.

> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
