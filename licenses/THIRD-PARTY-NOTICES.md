# Bestandteile Dritter

Fortissimo enthält Software und Schriften anderer Urheber. Deren Lizenzen gelten
unverändert weiter. Diese Datei wird mit `tools/lizenzen.py` erzeugt.

## Lizenztexte

- MIT: [texte/MIT.txt](texte/MIT.txt), mit dem je Paket unten genannten Rechteinhaber
- Apache 2.0: [texte/Apache-2.0.txt](texte/Apache-2.0.txt)
- PostgreSQL-Lizenz (Npgsql): [texte/PostgreSQL-Npgsql.txt](texte/PostgreSQL-Npgsql.txt)
- QuestPDF: eigene Lizenz samt Lizenzen der enthaltenen Bibliotheken (u. a. Skia,
  HarfBuzz, FreeType, libjpeg-turbo) unter [pakete/QuestPDF/](pakete/QuestPDF/)
- Weitere Hinweise der Herausgeber je Paket unter [pakete/](pakete/)
- .NET-Laufzeit im Browser: [dotnet-runtime/](dotnet-runtime/)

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

| Paket | Version | Lizenz | Rechteinhaber |
|---|---|---|---|
| BCrypt.Net-Next | 4.2.1 | MIT | 2006-2026 Chris McKee, Ryan D. Emerl, Damien Miller |
| BouncyCastle.Cryptography | 2.7.0 | MIT | Copyright © Legion of the Bouncy Castle Inc. 2000-2026 |
| CommunityToolkit.HighPerformance | 8.4.0 | MIT | (c) .NET Foundation and Contributors. All rights reserved. |
| Cronos | 0.13.0 | MIT | Copyright © 2016–2026 Hangfire OÜ. |
| Humanizer.Core | 2.14.1 | MIT | Copyright (c) .NET Foundation and Contributors |
| Lib.Net.Http.EncryptedContentEncoding | 2.1.1 | MIT | Copyright © 2017 - 2025 Tomasz Pęczek |
| Lib.Net.Http.WebPush | 3.3.1 | MIT | Copyright © 2018 - 2025 Tomasz Pęczek |
| MailKit | 4.18.2 | MIT | .NET Foundation and Contributors |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.AspNetCore.Authorization | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.AspNetCore.Components.Authorization | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.AspNetCore.Components.Forms | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.AspNetCore.Components.Web | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.AspNetCore.Components.WebAssembly | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.AspNetCore.Components | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.AspNetCore.Metadata | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Bcl.Cryptography | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Build.Framework | 18.0.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.CodeAnalysis.Common | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.CodeAnalysis.CSharp.Workspaces | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.CodeAnalysis.CSharp | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.CodeAnalysis.Workspaces.Common | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.CodeAnalysis.Workspaces.MSBuild | 5.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.EntityFrameworkCore.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.EntityFrameworkCore.Relational | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.EntityFrameworkCore | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Configuration.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Configuration.Binder | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Configuration.FileExtensions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Configuration.Json | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Configuration | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.DependencyModel | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Diagnostics.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Diagnostics | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.FileProviders.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.FileProviders.Physical | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.FileSystemGlobbing | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Http | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Localization.Abstractions | 10.0.1 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Localization | 10.0.1 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Logging.Abstractions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Logging | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Options.ConfigurationExtensions | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Options | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Primitives | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.Extensions.Validation | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.IdentityModel.Abstractions | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.IdentityModel.JsonWebTokens | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.IdentityModel.Logging | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.IdentityModel.Protocols.OpenIdConnect | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.IdentityModel.Protocols | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.IdentityModel.Tokens | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.JSInterop.WebAssembly | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.JSInterop | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.VisualStudio.SolutionPersistence | 1.0.52 | MIT | © Microsoft Corporation. All rights reserved. |
| MimeKit | 4.18.2 | MIT | .NET Foundation and Contributors |
| Minio | 7.0.0 | Apache-2.0 | Copyright (c) Minio. All rights reserved |
| Mono.TextTemplating | 3.0.0 | MIT | Mikayla Hutchinson |
| MudBlazor | 9.17.0 | MIT | Copyright 2026 MudBlazor |
| Newtonsoft.Json | 13.0.4 | MIT | Copyright © James Newton-King 2008 |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | PostgreSQL | Copyright 2025 © The Npgsql Development Team |
| Npgsql | 10.0.4 | PostgreSQL | Copyright 2025 © The Npgsql Development Team |
| QuestPDF | 2026.9.2 | eigene Lizenz, siehe Paketordner | Marcin Ziąbek, QuestPDF contributors |
| System.CodeDom | 6.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| System.Composition.AttributedModel | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| System.Composition.Convention | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| System.Composition.Hosting | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| System.Composition.Runtime | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| System.Composition.TypedParts | 9.0.0 | MIT | © Microsoft Corporation. All rights reserved. |
| System.IdentityModel.Tokens.Jwt | 8.19.2 | MIT | © Microsoft Corporation. All rights reserved. |
| System.IO.Hashing | 9.0.4 | MIT | © Microsoft Corporation. All rights reserved. |
| System.Reactive | 6.0.1 | MIT | Copyright (c) .NET Foundation and Contributors. |
| System.Security.Cryptography.Pkcs | 10.0.16 | MIT | © Microsoft Corporation. All rights reserved. |
