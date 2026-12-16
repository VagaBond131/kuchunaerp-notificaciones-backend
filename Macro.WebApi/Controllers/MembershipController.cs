using Macro.Service;
using Macro.Service.DTO;
using Macro.Service.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Macro.WebApi.Controllers
{
    [ApiController]
    public class MembershipController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly ITokenService _tokenService;

        public MembershipController(IAuthService authService, ITokenService tokenService)
        {
            _authService = authService;
            _tokenService = tokenService;
        }
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDTO loginDto)
        {
            try
            {
                var resp = await _authService.getLogin2FA(loginDto);
                if (resp.Estado)
                {
                    string[] respToken = resp.TokenAccess.Split(",");
                    if (respToken.Length > 1)
                    {
                        var user_jwt = respToken[0];
                        var refreshToken = respToken[1];
                        var expire = respToken[2];
                        var codEmpresa = resp.CodEmpresa;
                        var codUsuario = resp.CodUsuario;
                        var codSesion = resp.CodSesion;
                        return Ok(new { user_jwt, refreshToken, expire, codEmpresa, codUsuario, codSesion });
                    }
                    else return Ok(resp);
                }
                else return BadRequest(resp.Mensaje);
            }
            catch (System.Exception e)
            {
                return BadRequest("Error try login:"+e.Message);
            }
        }

        [HttpPost("login2FA")]
        public async Task<IActionResult> Login2FA([FromBody] Login2FA loginDto)
        {
            try
            {
                var userJwtArray = await _authService.Login2FA(loginDto);
                if(userJwtArray.Count == 1)
                    return BadRequest(userJwtArray[0]);
                var user_jwt = userJwtArray[0];
                var refreshToken = userJwtArray[1];
                var expire = userJwtArray[2];
                var codSesion = userJwtArray[3];
                return Ok(new { user_jwt, refreshToken, expire, codSesion });
            }
            catch (System.Exception)
            {
                return BadRequest("Error al iniciar sesión");
            }

        }
        [HttpPost("access")]
        public async Task<IActionResult> LoginPlataforma([FromBody] AccessDTO loginDto)
        {
            try
            {
                var userJwtArray = await _authService.getLogin2FA(loginDto);
                if (userJwtArray.Count == 1)
                    return BadRequest(userJwtArray[0]);
                var user_jwt = userJwtArray[0];
                var refreshToken = userJwtArray[1];
                var expire = userJwtArray[2];
                var codUsuario = userJwtArray[3];
                return Ok(new { user_jwt, refreshToken, expire, codUsuario });
            }
            catch (System.Exception)
            {
                return BadRequest("Error al iniciar sesión");
            }

        }
        [Authorize]
        [HttpPost("qrAccess")]
        public async Task<IActionResult> QrAccess([FromBody] QrAccessRequest request)
        {
            try
            {
                var response = await _authService.qrAccess(request);
                if (!response.Estado)
                {
                    return BadRequest(response.Mensaje);
                }

                return Ok(response);
            }
            catch (System.Exception e)
            {
                return BadRequest("Error al generar QR: " + e.Message);
            }
        }

        [HttpPost("refreshtoken")]
        public async Task<IActionResult> RefreshToken([FromBody] PostRefreshToken refreshToken)
        {
            try
            {
                UsuarioDTO userDto = await _authService.VerifyAndRetrieveUserByRefreshToken(refreshToken);

                if (userDto == null)
                {
                    return BadRequest("Invalid refresh token");
                }
                else if(userDto.Estado!=null)
                {
                    return BadRequest(userDto.Estado);
                }
                var token = _tokenService.GenerateJwtToken(userDto);
                Guid? codSesion = null;
                if (refreshToken.TipoUsuario != 9) codSesion = await _authService.UpsertSesionActiva(userDto, refreshToken.agente, token.Jti);
                string user_jwt = token.Token;
                return Ok(new { user_jwt, refreshToken.RefreshToken, codSesion });
            }
            catch (Exception e)
            {
                return BadRequest("Invalid refresh token: " + e.Message);
            }
        }
    }
}
