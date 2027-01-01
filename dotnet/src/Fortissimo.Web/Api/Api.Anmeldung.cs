using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Auth;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Anmeldung - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task<TokenPaar> Anmelden(string email, string passwort) =>
        Poste<TokenPaar>("auth/login", new LoginDto { Email = email, Password = passwort });

    public Task PasswortAendern(string aktuell, string neu) =>
        Poste("auth/passwort-aendern", new PasswortAendernDto { AktuellesPasswort = aktuell, NeuesPasswort = neu });

    /// Ohne Anmeldung ([AllowAnonymous] am AuthController, eigene Ratenbegrenzung). Die
    /// Meldung des Servers kommt unveraendert zurueck: Sie lautet fuer eine bekannte wie
    /// fuer eine unbekannte Adresse gleich ("Falls ein Konto zu dieser Adresse existiert,
    /// wurde eine E-Mail verschickt.") und verraet damit bewusst nicht, ob es das Konto
    /// gibt. Eine eigene, "hilfreichere" Meldung an dieser Stelle waere genau die Luecke,
    /// die der Server vermeidet.
    public Task<MeldungAntwort> PasswortVergessen(string email) =>
        Poste<MeldungAntwort>("auth/passwort-vergessen", new PasswortVergessenDto { Email = email });

    /// Ebenfalls ohne Anmeldung, mit eigener Ratenbegrenzung. Das Geheimnis ist der Token
    /// aus der Mail; ein abgelaufener oder falscher Token endet in einer Servermeldung.
    public Task PasswortZuruecksetzen(string token, string neuesPasswort) =>
        Poste("auth/passwort-zuruecksetzen", new PasswortZuruecksetzenDto { Token = token, NeuesPasswort = neuesPasswort });
}
