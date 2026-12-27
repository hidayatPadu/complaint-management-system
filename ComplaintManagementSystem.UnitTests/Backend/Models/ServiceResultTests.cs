using ComplaintManagementSystem.Backend.Models.Common;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Models;

public sealed class ServiceResultTests
{
    [Fact]
    public void Success_SetsIsSuccessAndValue()
    {
        ServiceResult<string> result = ServiceResult<string>.Success("OK");

        Assert.True(result.IsSuccess);
        Assert.Equal("OK", result.Value);
        Assert.Equal(ResultErrorType.None, result.ErrorType);
        Assert.Null(result.ErrorMessage);
        Assert.Null(result.ErrorField);
    }

    [Fact]
    public void Validation_PreservesErrorMessageAndOptionalField()
    {
        ServiceResult<string> withField = ServiceResult<string>.Validation("Tidak sah.", errorField: "rowVersion");
        Assert.False(withField.IsSuccess);
        Assert.Equal(ResultErrorType.Validation, withField.ErrorType);
        Assert.Equal("Tidak sah.", withField.ErrorMessage);
        Assert.Equal("rowVersion", withField.ErrorField);

        ServiceResult<string> withoutField = ServiceResult<string>.Validation("Salah.");
        Assert.Null(withoutField.ErrorField);
    }

    [Fact]
    public void OtherFactories_SetExpectedErrorTypes()
    {
        Assert.Equal(ResultErrorType.Unauthorized, ServiceResult<int>.Unauthorized("401").ErrorType);
        Assert.Equal(ResultErrorType.NotFound, ServiceResult<int>.NotFound("404").ErrorType);
        Assert.Equal(ResultErrorType.Conflict, ServiceResult<int>.Conflict("409").ErrorType);
        Assert.Equal(ResultErrorType.ServiceUnavailable, ServiceResult<int>.ServiceUnavailable("503").ErrorType);
    }
}

