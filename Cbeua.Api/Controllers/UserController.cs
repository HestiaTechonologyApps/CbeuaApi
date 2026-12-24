using Cbeua.Api.Security;
﻿using Cbeua.Core.Helpers;
using Cbeua.Domain.DTO;
using Cbeua.Domain.Entities;
using Cbeua.Domain.Entities;
using Cbeua.Domain.Interfaces.IServices;
using CbeuaAPI.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Cbeua.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class UserController : Api_BaseController
    {
        private readonly IUserService _service;
        public UserController(IUserService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<CustomApiResponse> GetAll()
        {
            var response = new CustomApiResponse();
            try
            {
                var users = await _service.GetAllAsync();
                response.IsSucess = true;
                response.Value = users;
                response.StatusCode = 200;
            }
            catch (Exception ex)
            {
                 response.IsSucess = false;
                response.Error = ex.Message;
                response.StatusCode = 500;
            }
            return response;
        }
        [HttpGet("{id}")]
        public async Task<CustomApiResponse> GetById(int id)
        {
            var response = new CustomApiResponse();
            var user = await _service.GetByIdAsync(id);
            if (user == null)
            {
                response.IsSucess = false;
                response.Error = "Not found";
                response.StatusCode = 404;
            }
            else
            {
                response.IsSucess = true;
                response.Value = user;
                response.StatusCode = 200;
            }
            return response;
        }
        



        [Authorize(Policy = AuthPolicies.AdminOnly)]
        



        [HttpPost]
        public async Task<CustomApiResponse> Create([FromBody] User user)
        {
            var response = new CustomApiResponse();
            try
            {
                var created = await _service.CreateAsync(user);
                response.IsSucess = true;
                response.Value = created;
                response.StatusCode = 201;
            }
            catch (Exception ex)
            {
                response.IsSucess = false;
                response.Error = ex.Message;
                response.StatusCode = 500;
            }
            return response;
        }
        [Authorize(Policy = AuthPolicies.AdminOnly)]
        [HttpPut("{id}")]
        public async Task<CustomApiResponse> Update(int id, [FromBody] User user)
        {
            var response = new CustomApiResponse();

            if (id != user.UserId)
            {
                response.IsSucess = false;
                response.Error = "Id mismatch";
                response.StatusCode = 400;
                return response;
            }

            var updated = await _service.UpdateAsync(user);
            if (!updated)
            {
                response.IsSucess = false;
                response.Error = "Not found";
                response.StatusCode = 404;
            }
            else
            {
                // ✅ Hide password before sending response
                user.PasswordHash = "";

                response.IsSucess = true;
                response.Value = user;
                response.StatusCode = 200;
            }

            return response;
        }
        [Authorize(Policy = AuthPolicies.AdminOnly)]
        [HttpDelete("{id}")]
        public async Task<CustomApiResponse> Delete(int id)
        {
            var response = new CustomApiResponse();
            var deleted = await _service.DeleteAsync(id);
            if (!deleted)
            {
                response.IsSucess = false;
                response.Error = "Not found";
                response.StatusCode = 404;
            }
            else
            {
                response.IsSucess = true;
                response.Value = null;
                response.StatusCode = 204;
            }
            return response;
        }


        [HttpPost("ChangePassWord")]
        public async Task<CustomApiResponse> ChangePassWord([FromBody] PasswordChangeRequest passwordChangeRequest)
        {
            // Only an admin may change another user's password.
            if (!User.IsAdmin() && passwordChangeRequest.UserId != User.GetUserId())
                return ApiResponseFactory.Fail("You can only change your own password", System.Net.HttpStatusCode.Forbidden);
            return await _service.ChangePassWord(passwordChangeRequest);

        }
        [HttpPost("{id}/update-partially")]
        public async Task<CustomApiResponse> UpdateUserPartially(int id, [FromBody] UserPartialUpdateDTO dto)
        {
            try
            {
                if (id != dto.UserId)
                    return ApiResponseFactory.Fail("Id mismatch", System.Net.HttpStatusCode.BadRequest);

                if (!User.IsAdmin() && id != User.GetUserId())
                    return ApiResponseFactory.Fail("You can only update your own account", System.Net.HttpStatusCode.Forbidden);

                return await _service.UpdateUserPartially(id, dto);
            }
            catch (Exception ex)
            {
                return ApiResponseFactory.Exception(ex);
            }
        }

        [HttpGet("paged")]
        public async Task<CustomApiResponse> GetPagedUsers([FromQuery] UserPaginationParams parameters)
        {
            var response = new CustomApiResponse();
            try
            {
                var pagedResult = await _service.GetPagedUsersAsync(parameters);
                response.IsSucess = true;
                response.Value = pagedResult;
                response.StatusCode = 200;
            }
            catch (Exception ex)
            {
                response.IsSucess = false;
                response.Error = ex.Message;
                response.StatusCode = 500;
            }
            return response;
        }


    }



}

