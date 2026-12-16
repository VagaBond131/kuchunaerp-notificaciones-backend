using Macro.Entity;
using Macro.Entity.Common;
using Macro.Service;
using Macro.Service.DTO;
using Macro.Service.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using static System.Net.Mime.MediaTypeNames;

namespace Macro.WebApi.Controllers
{
    [Authorize]
    [ApiController]
    public class MacroServicioController : ControllerBase
    {
        private readonly IService servicio;

        public MacroServicioController(IService _servicio)
        {
            servicio = _servicio;
        }

        [HttpPost]
        [Route("api/MacroServicio/GetListProcedure")]
        public async Task<ActionResult<CollectionResponse<Object>>> GetListProcedure(RequestBody data)
        {
            try
            {
                return Ok(await servicio.getListProcedure(data));
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
        [HttpPost]
        [Route("api/MacroServicio/GetProcedure")]
        public async Task<ActionResult<object>> GetProcedure(RequestBody data)
        {
            try
            {
                return Ok(await servicio.getProcedure(data));
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost]
        [Route("api/MacroServicio/GetProcedureMulti")]
        public async Task<ActionResult> GetProcedureMulti(RequestBody data)
        {
            try
            {
                return Ok(await servicio.getProcedureMulti(data));
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost]
        [Route("api/MacroServicio/SetProcedure")]
        public async Task<ActionResult> SetProcedure(RequestBody data)
        {
            try
            {
                return Ok(await servicio.setProcedure(data));
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost, DisableRequestSizeLimit]
        [Route("api/MacroServicio/SetProcedureFile")]
        public async Task<ActionResult> SetProcedureFile([FromForm] RequestFiles data)
        {
            try
            {
                return Ok(await servicio.setProcedureFile(data));
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

    }
}
