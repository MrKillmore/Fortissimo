# Bestandteile Dritter

Fortissimo enthält Software und Schriften anderer Urheber. Deren Lizenzen gelten
unverändert weiter. Diese Datei wird mit `tools/lizenzen.py` erzeugt.

## Lizenztexte

- MIT: [texte/MIT.txt](texte/MIT.txt), mit dem je Paket unten genannten Rechteinhaber
- Apache 2.0: [texte/Apache-2.0.txt](texte/Apache-2.0.txt)
- PostgreSQL-Lizenz (Npgsql): [texte/PostgreSQL-Npgsql.txt](texte/PostgreSQL-Npgsql.txt)
- QuestPDF: eigene Lizenz, https://www.questpdf.com/license/community.html

In den Docker-Images liegen zusätzlich die Lizenz- und Hinweisdateien, die die
Pakete selbst mitbringen (Ordner `licenses/pakete/`).

Dieses Programm verwendet FreeType (© The FreeType Project, www.freetype.org) und
beruht in Teilen auf der Arbeit der Independent JPEG Group.

## Schriften

| Schrift | Verwendung | Lizenz |
|---|---|---|
| Roboto | PDF-Dokumente | [Apache 2.0](texte/Apache-2.0.txt), Copyright 2011 Google Inc. |
| Lato | in QuestPDF enthalten | [SIL OFL 1.1](texte/OFL-Lato.txt) |
| Inter | Oberfläche | [SIL OFL 1.1](texte/OFL-Inter.txt) |
| IBM Plex Mono | Oberfläche | [SIL OFL 1.1](texte/OFL-IBM-Plex.txt) |

## Basis-Images

Die Docker-Images bauen auf `mcr.microsoft.com/dotnet/aspnet` und `nginx:alpine`
auf. Deren Bestandteile bringen ihre eigenen Lizenzen mit; sie liegen in den
Images an den dort üblichen Stellen.

## Pakete

| Paket | Version | Lizenz | Rechteinhaber | Link |
|---|---|---|---|---|
| BCrypt.Net-Next | 4.2.1 | MIT | 2006-2026 Chris McKee, Ryan D. Emerl, Damien Miller | [Paket](https://www.nuget.org/packages/BCrypt.Net-Next/4.2.1) |
| BouncyCastle.Cryptography | 2.7.0 | MIT | Copyright © Legion of the Bouncy Castle Inc. 2000-2026 | [Paket](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) |
| CommunityToolkit.HighPerformance | 8.4.0 | MIT | (c) .NET Foundation and Contributors. All rights reserved. | [Paket](https://www.nuget.org/packages/CommunityToolkit.HighPerformance/8.4.0) |
| Cronos | 0.13.0 | MIT | Copyright © 2016–2026 Hangfire OÜ. | [Paket](https://www.nuget.org/packages/Cronos/0.13.0) |
| Humanizer.Core | 2.14.1 | MIT | Copyright (c) .NET Foundation and Contributors | [Paket](https://www.nuget.org/packages/Humanizer.Core/2.14.1) |
| Lib.Net.Http.EncryptedContentEncoding | 2.1.1 | MIT | Copyright © 2017 - 2025 Tomasz Pęczek | [Paket](https://www.nuget.org/packages/Lib.Net.Http.EncryptedContentEncoding/2.1.1) |
| Lib.Net.Http.WebPush | 3.3.1 | MIT | Copyright © 2018 - 2025 Tomasz Pęczek | [Paket](https://www.nuget.org/packages/Lib.Net.Http.WebPush/3.3.1) |
| MailKit | 4.18.2 | MIT | .NET Foundation and Contributors | [Paket](https://www.nuget.org/packages/MailKit/4.18.2) |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Authentication.JwtBearer/10.0.16) |
| Microsoft.AspNetCore.Authorization | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Authorization/10.0.16) |
| Microsoft.AspNetCore.Components.Authorization | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Components.Authorization/10.0.16) |
| Microsoft.AspNetCore.Components.Forms | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Components.Forms/10.0.16) |
| Microsoft.AspNetCore.Components.Web | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Components.Web/10.0.16) |
| Microsoft.AspNetCore.Components.WebAssembly | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Components.WebAssembly/10.0.16) |
| Microsoft.AspNetCore.Components | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Components/10.0.16) |
| Microsoft.AspNetCore.Metadata | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.AspNetCore.Metadata/10.0.16) |
| Microsoft.Bcl.Cryptography | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Bcl.Cryptography/10.0.16) |
| Microsoft.Build.Framework | 18.0.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Build.Framework/18.0.2) |
| Microsoft.CodeAnalysis.Common | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Common/5.0.0) |
| Microsoft.CodeAnalysis.CSharp.Workspaces | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp.Workspaces/5.0.0) |
| Microsoft.CodeAnalysis.CSharp | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp/5.0.0) |
| Microsoft.CodeAnalysis.Workspaces.Common | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Workspaces.Common/5.0.0) |
| Microsoft.CodeAnalysis.Workspaces.MSBuild | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Workspaces.MSBuild/5.0.0) |
| Microsoft.EntityFrameworkCore.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Abstractions/10.0.16) |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Design/10.0.16) |
| Microsoft.EntityFrameworkCore.Relational | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Relational/10.0.16) |
| Microsoft.EntityFrameworkCore | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore/10.0.16) |
| Microsoft.Extensions.Configuration.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.Abstractions/10.0.16) |
| Microsoft.Extensions.Configuration.Binder | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.Binder/10.0.16) |
| Microsoft.Extensions.Configuration.FileExtensions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.FileExtensions/10.0.16) |
| Microsoft.Extensions.Configuration.Json | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.Json/10.0.16) |
| Microsoft.Extensions.Configuration | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Configuration/10.0.16) |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection.Abstractions/10.0.16) |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection/10.0.16) |
| Microsoft.Extensions.DependencyModel | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.DependencyModel/10.0.16) |
| Microsoft.Extensions.Diagnostics.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Diagnostics.Abstractions/10.0.16) |
| Microsoft.Extensions.Diagnostics | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Diagnostics/10.0.16) |
| Microsoft.Extensions.FileProviders.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.FileProviders.Abstractions/10.0.16) |
| Microsoft.Extensions.FileProviders.Physical | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.FileProviders.Physical/10.0.16) |
| Microsoft.Extensions.FileSystemGlobbing | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.FileSystemGlobbing/10.0.16) |
| Microsoft.Extensions.Http | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Http/10.0.16) |
| Microsoft.Extensions.Localization.Abstractions | 10.0.1 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Localization.Abstractions/10.0.1) |
| Microsoft.Extensions.Localization | 10.0.1 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Localization/10.0.1) |
| Microsoft.Extensions.Logging.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Logging.Abstractions/10.0.16) |
| Microsoft.Extensions.Logging | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Logging/10.0.16) |
| Microsoft.Extensions.Options.ConfigurationExtensions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Options.ConfigurationExtensions/10.0.16) |
| Microsoft.Extensions.Options | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Options/10.0.16) |
| Microsoft.Extensions.Primitives | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Primitives/10.0.16) |
| Microsoft.Extensions.Validation | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.Extensions.Validation/10.0.16) |
| Microsoft.IdentityModel.Abstractions | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.IdentityModel.Abstractions/8.19.2) |
| Microsoft.IdentityModel.JsonWebTokens | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.IdentityModel.JsonWebTokens/8.19.2) |
| Microsoft.IdentityModel.Logging | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.IdentityModel.Logging/8.19.2) |
| Microsoft.IdentityModel.Protocols.OpenIdConnect | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.IdentityModel.Protocols.OpenIdConnect/8.19.2) |
| Microsoft.IdentityModel.Protocols | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.IdentityModel.Protocols/8.19.2) |
| Microsoft.IdentityModel.Tokens | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.IdentityModel.Tokens/8.19.2) |
| Microsoft.JSInterop.WebAssembly | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.JSInterop.WebAssembly/10.0.16) |
| Microsoft.JSInterop | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.JSInterop/10.0.16) |
| Microsoft.VisualStudio.SolutionPersistence | 1.0.52 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/Microsoft.VisualStudio.SolutionPersistence/1.0.52) |
| MimeKit | 4.18.2 | MIT | .NET Foundation and Contributors | [Paket](https://www.nuget.org/packages/MimeKit/4.18.2) |
| Minio | 7.0.0 | Apache-2.0 | Copyright (c) Minio. All rights reserved | [Paket](https://www.nuget.org/packages/Minio/7.0.0) |
| Mono.TextTemplating | 3.0.0 | MIT | Mikayla Hutchinson | [Paket](https://www.nuget.org/packages/Mono.TextTemplating/3.0.0) |
| MudBlazor | 9.17.0 | MIT | Copyright 2026 MudBlazor | [Paket](https://www.nuget.org/packages/MudBlazor/9.17.0) |
| Newtonsoft.Json | 13.0.4 | MIT | Copyright © James Newton-King 2008 | [Paket](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4) |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | PostgreSQL | Copyright 2025 © The Npgsql Development Team | [Paket](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.4) |
| Npgsql | 10.0.4 | PostgreSQL | Copyright 2025 © The Npgsql Development Team | [Paket](https://www.nuget.org/packages/Npgsql/10.0.4) |
| QuestPDF | 2026.9.2 | eigene Lizenz | Marcin Ziąbek, QuestPDF contributors | [Paket](https://www.nuget.org/packages/QuestPDF/2026.9.2) |
| System.CodeDom | 6.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.CodeDom/6.0.0) |
| System.Composition.AttributedModel | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.Composition.AttributedModel/9.0.0) |
| System.Composition.Convention | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.Composition.Convention/9.0.0) |
| System.Composition.Hosting | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.Composition.Hosting/9.0.0) |
| System.Composition.Runtime | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.Composition.Runtime/9.0.0) |
| System.Composition.TypedParts | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.Composition.TypedParts/9.0.0) |
| System.IdentityModel.Tokens.Jwt | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.IdentityModel.Tokens.Jwt/8.19.2) |
| System.IO.Hashing | 9.0.4 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.IO.Hashing/9.0.4) |
| System.Reactive | 6.0.1 | MIT | Copyright (c) .NET Foundation and Contributors. | [Paket](https://www.nuget.org/packages/System.Reactive/6.0.1) |
| System.Security.Cryptography.Pkcs | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. | [Paket](https://www.nuget.org/packages/System.Security.Cryptography.Pkcs/10.0.16) |
