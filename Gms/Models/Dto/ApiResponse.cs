namespace Gms.Models.Dto;

// Standard envelope for every API endpoint.
public class ApiResponse<T>
{
    public bool Success { get; init; }
    public string? Message { get; init; }
    public T? Data { get; init; }
}

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string? message = null) =>
        new() { Success = true, Message = message, Data = data };

    public static ApiResponse<object?> Ok(string? message = null) =>
        new() { Success = true, Message = message };

    public static ApiResponse<object?> Fail(string message) =>
        new() { Success = false, Message = message };

    public static ApiResponse<T> Fail<T>(string message) =>
        new() { Success = false, Message = message };
}
