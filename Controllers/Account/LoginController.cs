// <copyright company="Vermessungsamt Winterthur">
//      Author: Edgar Butwilowski
//      Copyright (c) Vermessungsamt Winterthur. All rights reserved.
// </copyright>
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.IdentityModel.Tokens.Jwt;
using Npgsql;
using roadwork_portal_service.Model;
using roadwork_portal_service.Configuration;
using roadwork_portal_service.Helper;
using roadwork_portal_service.ElasticsearchLogger;
using Microsoft.AspNetCore.Connections.Features;

namespace roadwork_portal_service.Controllers;

[ApiController]
[Route("Account/[controller]")]
public class LoginController : ControllerBase
{
    private readonly ILogger<LoginController> _logger;
    private readonly IElasticsearchLogger _eslogger;
    private readonly LoginAttemptLimiter _loginLimiter;
    private const string InvalidCredentialsMessage = "No or bad login credentials provided.";

    // Preserve the existing 400 status and generic message for every rejected credential set.
    private IActionResult InvalidCredentials() => BadRequest(InvalidCredentialsMessage);
    public class EndSessionRequest
    {
        public string LogoutUser { get; set; }
    }

    public LoginController(ILogger<LoginController> logger, IElasticsearchLogger eslogger, LoginAttemptLimiter loginLimiter)
    {
        _logger = logger;
        _eslogger = eslogger;
        _loginLimiter = loginLimiter;
    }

    /// <summary>
    /// Authenticates a user and returns a security token string
    /// </summary>
    /// <param name="receivedUser"></param>
    /// <param name="dryRun"></param>
    /// <returns>A security token string for the authenticated user</returns>
    /// <remarks>
    /// Sample request:
    ///     POST /Account/Login?chosenrole=orderer
    ///     {
    ///        "mailAddress": "...",
    ///        "passPhrase": "..."
    ///     }
    /// </remarks>
    /// <response code="200">Returns the security token</response>
    /// <response code="400">If user data is missing</response>
    /// <response code="401">If user could not be authenticated</response>
    [HttpPost]
    [EnableRateLimiting(LoginRateLimitSettings.PolicyName)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Login([FromBody] User receivedUser, bool dryRun = false)
    {
        if (receivedUser == null || receivedUser.mailAddress == null)
        {
            // login data is missing something important, thus:
            _logger.LogWarning("No mail address provided in a login attempt.");
            return InvalidCredentials();
        }

        receivedUser.mailAddress = receivedUser.mailAddress.ToLower().Trim();

        if (receivedUser.mailAddress == String.Empty || receivedUser.mailAddress.Any(Char.IsWhiteSpace))
        {
            // login data is missing something important, thus:
            _logger.LogWarning("No mail address provided in a login attempt.");
            return InvalidCredentials();
        }

        if (!_loginLimiter.TryBegin(receivedUser.mailAddress, out var attempt, out var retryAfter))
        {
            LoginRateLimitSettings.SetRetryAfter(HttpContext, retryAfter);
            _loginLimiter.LogRejection("account", _logger, _eslogger);
            return StatusCode(StatusCodes.Status429TooManyRequests, LoginRateLimitSettings.RejectedMessage);
        }

        using var loginAttempt = attempt;
        IActionResult RejectCredentials()
        {
            loginAttempt?.MarkFailed();
            return InvalidCredentials();
        }

        string logAddress = SecurityHardening.LogField(receivedUser.mailAddress);
        _logger.LogInformation("User {MailAddress} tries to log in.", logAddress);

        if (receivedUser.passPhrase == null || receivedUser.passPhrase.Trim().Equals(""))
        {
            // login data is missing something important, thus:
            _logger.LogWarning("Empty passphrase provided by user {MailAddress} in a login attempt.", logAddress);
            return RejectCredentials();
        }

        if (receivedUser.chosenRole == null || receivedUser.chosenRole.Trim().Equals(""))
        {
            // login data is missing something important, thus:
            _logger.LogWarning("No chosen role provided by user {MailAddress} in a login attempt.", logAddress);
            return RejectCredentials();
        }

        _logger.LogInformation("User {MailAddress} tries password authentication.", logAddress);

        // get corresponding user from database:
        User userFromDb = LoginController._getUserFromDatabase(receivedUser.mailAddress, dryRun);

        LoginController._updateLoginTimestamp(receivedUser.mailAddress, dryRun);

        if (userFromDb != null)
        {
            _logger.LogInformation("User {MailAddress} was found in the database.", logAddress);

            if (!userFromDb.active)
            {
                _logger.LogWarning("Inactive user {MailAddress} tried to log in.", logAddress);
                return RejectCredentials();
            }

            if (!userFromDb.hasRole(receivedUser.chosenRole))
            {
                _logger.LogWarning("User {MailAddress} selected an unassigned role; login was canceled.", logAddress);
                return RejectCredentials();
            }

            if (!_loginLimiter.Enabled && userFromDb.lastLoginAttempt != null)
            {
                // Retain the legacy delay only if the new limiter is explicitly disabled.
                DateTime currentDatabaseTime = (DateTime)userFromDb.databaseTime;
                DateTime lastLoginAttemptTime = (DateTime)userFromDb.lastLoginAttempt;
                double diffInSeconds = (currentDatabaseTime - lastLoginAttemptTime).TotalSeconds;
                if (diffInSeconds < 3)
                {
                    Thread.Sleep(3000);
                }
            }

            string hashedPassphrase = HelperFunctions.hashPassphrase(receivedUser.passPhrase);
            bool passphraseMatches = userFromDb.mailAddress != null &&
                userFromDb.passPhrase != null &&
                userFromDb.passPhrase.Equals(hashedPassphrase);

            if (!passphraseMatches && userFromDb.passPhrase != null && AppConfig.legacySalt != null)
            {
                string legacyHashedPassphrase = HelperFunctions.hashPassphrase(
                    receivedUser.passPhrase, AppConfig.legacySalt);

                if (userFromDb.passPhrase.Equals(legacyHashedPassphrase))
                {
                    passphraseMatches = true;
                    LoginController._updatePassphraseHash(
                        receivedUser.mailAddress, hashedPassphrase, dryRun);
                    _logger.LogInformation(
                        "Password hash of user {MailAddress} was migrated to the current salt.", logAddress);
                }
            }

            if (passphraseMatches)
            {
                string securityKey = AppConfig.Configuration.GetValue<string>("SecurityKey");
                byte[] securityKeyByteArray = Encoding.UTF8.GetBytes(securityKey);
                SymmetricSecurityKey key = new SymmetricSecurityKey(securityKeyByteArray);
                SigningCredentials signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

                List<Claim> userClaims = new List<Claim>();
                userClaims.Add(new Claim(ClaimTypes.NameIdentifier, userFromDb.uuid));
                userClaims.Add(new Claim(ClaimTypes.Email, userFromDb.mailAddress));
                userClaims.Add(new Claim(ClaimTypes.GivenName, userFromDb.firstName));
                userClaims.Add(new Claim(ClaimTypes.Name, userFromDb.lastName));
                userClaims.Add(new Claim(ClaimTypes.Role, receivedUser.chosenRole));

                string serviceDomain = AppConfig.Configuration.GetValue<string>("URL:ServiceDomain");
                string serviceBasePath = AppConfig.Configuration.GetValue<string>("URL:ServiceBasePath");

                JwtSecurityToken securityToken = new JwtSecurityToken(
                    issuer: serviceDomain + serviceBasePath,
                    audience: serviceDomain + serviceBasePath,
                    claims: userClaims,
                    signingCredentials: signingCredentials,
                    expires: DateTime.UtcNow.AddDays(2)
                );

                string securityTokenString = new JwtSecurityTokenHandler().WriteToken(securityToken);

                _logger.LogInformation("User {MailAddress} has logged in.", logAddress);
                string safeUserOK = ExtractSafeUsername(receivedUser.mailAddress);
                string safeRoleOK = SecurityHardening.LogField(receivedUser.chosenRole?.Trim());                
                _eslogger.LogWarning($"Login_OK;{safeUserOK};{safeRoleOK}");
                return Ok(new { securityTokenString });
            }
            else
            {
                _logger.LogWarning("The provided credentials of user {MailAddress} did not match.", logAddress);
            }
        }
        else
        {
            _logger.LogWarning("User {MailAddress} could not be found in the database.", logAddress);
        }
        _logger.LogWarning("User {MailAddress} is not authenticated.", logAddress);
        string safeUser = ExtractSafeUsername(receivedUser.mailAddress);
        string safeRole = SecurityHardening.LogField(receivedUser.chosenRole?.Trim());
        _eslogger.LogWarning($"Login_FAILED;{safeUser};{safeRole}");
        return RejectCredentials();
    }


    [HttpPost("EndSession")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult EndSession([FromBody] EndSessionRequest request)
    {
        if (request == null || request.LogoutUser == null || request.LogoutUser.Trim().Equals(""))
        {
            _logger.LogWarning("No user provided for logout.");
            return BadRequest("No user provided for logout.");
        }

        string safeUser = ExtractSafeUsername(request.LogoutUser);

        _eslogger.LogInformation($"Logout_OK;{safeUser}");
        return Ok(new { message = "Logged out" });
    }


    public static User getAuthorizedUserFromDb(ClaimsPrincipal userFromService, bool dryRun)
    {
        Claim userMailAddressClaim = null;
        foreach (Claim userClaim in userFromService.Claims)
        {
            if (userClaim.Type == ClaimTypes.Email)
            {
                userMailAddressClaim = userClaim;
            }
        }
        string userMailAddress = null;
        if (userMailAddressClaim != null)
        {
            userMailAddress = userMailAddressClaim.Value.Trim().ToLower();
        }
        if (userMailAddress == null || userMailAddress.Equals(""))
        {
            return null;
        }
        User userFromDb = LoginController._getUserFromDatabase(userMailAddress, dryRun);
        return userFromDb;
    }

    private static User _getUserFromDatabase(string eMailAddress, bool dryRun)
    {
        if (dryRun) return null;

        User userFromDb = null;

        // get data of current user from database:
        using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
        {
            pgConn.Open();
            NpgsqlCommand selectComm = pgConn.CreateCommand();
            selectComm.CommandText = @"SELECT u.uuid, u.last_name, u.first_name, u.e_mail, u.pwd,
                        u.last_login_attempt, CURRENT_TIMESTAMP(0)::TIMESTAMP as database_time,
                        u.org_unit, o.name, o.abbreviation, o.is_civil_eng,
                        u.active, u.role_view, u.role_projectmanager, u.role_eventmanager, u.role_orderer,
                        u.role_trafficmanager, u.role_territorymanager, u.role_administrator
                        FROM ""wtb_ssp_users"" u
                        LEFT JOIN ""wtb_ssp_organisationalunits"" o ON u.org_unit = o.uuid
                        WHERE trim(lower(u.e_mail))=@e_mail";
            selectComm.Parameters.AddWithValue("e_mail", eMailAddress);

            using (NpgsqlDataReader reader = selectComm.ExecuteReader())
            {
                Boolean hasUser = reader.Read();
                if (hasUser)
                {
                    userFromDb = new User();
                    userFromDb.uuid = reader.GetGuid(reader.GetOrdinal("uuid")).ToString();
                    userFromDb.mailAddress = reader.GetString(reader.GetOrdinal("e_mail"));
                    userFromDb.passPhrase = reader.GetString(reader.GetOrdinal("pwd"));

                    userFromDb.lastName = reader.GetString(reader.GetOrdinal("last_name"));
                    userFromDb.firstName = reader.GetString(reader.GetOrdinal("first_name"));
                    userFromDb.lastLoginAttempt = !reader.IsDBNull(reader.GetOrdinal("last_login_attempt")) ? reader.GetDateTime(reader.GetOrdinal("last_login_attempt")) : null;
                    userFromDb.databaseTime = !reader.IsDBNull(reader.GetOrdinal("database_time")) ? reader.GetDateTime(reader.GetOrdinal("database_time")) : null;
                    OrganisationalUnit orgUnit = new OrganisationalUnit();
                    orgUnit.uuid = reader.GetGuid(reader.GetOrdinal("org_unit")).ToString();
                    orgUnit.name = reader.GetString(reader.GetOrdinal("name"));
                    orgUnit.abbreviation = reader.GetString(reader.GetOrdinal("abbreviation"));
                    orgUnit.isCivilEngineering = reader.GetBoolean(reader.GetOrdinal("is_civil_eng"));
                    userFromDb.organisationalUnit = orgUnit;
                    userFromDb.active = reader.GetBoolean(reader.GetOrdinal("active"));
                    userFromDb.grantedRoles.view = reader.GetBoolean(reader.GetOrdinal("role_view"));
                    userFromDb.grantedRoles.projectmanager = reader.GetBoolean(reader.GetOrdinal("role_projectmanager"));
                    userFromDb.grantedRoles.eventmanager = reader.GetBoolean(reader.GetOrdinal("role_eventmanager"));
                    userFromDb.grantedRoles.orderer = reader.GetBoolean(reader.GetOrdinal("role_orderer"));
                    userFromDb.grantedRoles.trafficmanager = reader.GetBoolean(reader.GetOrdinal("role_trafficmanager"));
                    userFromDb.grantedRoles.territorymanager = reader.GetBoolean(reader.GetOrdinal("role_territorymanager"));
                    userFromDb.grantedRoles.administrator = reader.GetBoolean(reader.GetOrdinal("role_administrator"));

                    if (userFromDb.lastName == null || userFromDb.lastName.Trim().Equals(""))
                    {
                        userFromDb.lastName = "Nachname unbekannt";
                    }

                    if (userFromDb.firstName == null || userFromDb.firstName.Trim().Equals(""))
                    {
                        userFromDb.firstName = "Vorname unbekannt";
                    }
                }
            }
            pgConn.Close();
        }

        return userFromDb;
    }

    private static void _updatePassphraseHash(string eMailAddress, string hashedPassphrase, bool dryRun)
    {
        if (dryRun) return;

        using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
        {
            pgConn.Open();
            NpgsqlCommand updatePassphraseComm = pgConn.CreateCommand();
            updatePassphraseComm.CommandText = @"UPDATE ""wtb_ssp_users""
                        SET pwd=@pwd
                        WHERE trim(lower(e_mail))=@e_mail";
            updatePassphraseComm.Parameters.AddWithValue("pwd", hashedPassphrase);
            updatePassphraseComm.Parameters.AddWithValue("e_mail", eMailAddress);
            updatePassphraseComm.ExecuteNonQuery();
            pgConn.Close();
        }
    }

    private static void _updateLoginTimestamp(string eMailAddress, bool dryRun)
    {
        if (dryRun) return;

        using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
        {
            pgConn.Open();
            NpgsqlCommand updateTimestampComm = pgConn.CreateCommand();
            updateTimestampComm.CommandText = "UPDATE \"wtb_ssp_users\"" +
                        " SET last_login_attempt=CURRENT_TIMESTAMP " +
                        " WHERE trim(lower(e_mail))=@e_mail";
            updateTimestampComm.Parameters.AddWithValue("e_mail", eMailAddress);
            updateTimestampComm.ExecuteNonQuery();

            pgConn.Close();
        }
    }
    
    private static string ExtractSafeUsername(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "";

        var cleaned = SecurityHardening.LogField(email.Trim());
        var atParts = cleaned.Split('@');
        if (atParts.Length == 0) return "";

        var nameParts = atParts[0].Split('.');
        if (nameParts.Length == 2)
        {
            var first = nameParts[0];
            var second = nameParts[1];
            return SecurityHardening.LogField(first + second.Substring(0, Math.Min(2, second.Length)));
        }

        return "Failed";
    }

}

