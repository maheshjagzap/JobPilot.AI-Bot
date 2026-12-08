namespace JobApplyBot.DTOs;

/// <summary>
/// Consistent JSON envelope used by every API endpoint.
/// </summary>
public class ApiResponse
{
    public bool   Success { get; init; }
    public string Message { get; init; } = string.Empty;

    public static ApiResponse Ok(string message = "Success")
        => new() { Success = true,  Message = message };

    public static ApiResponse Fail(string message)
        => new() { Success = false, Message = message };
}

public class ApiResponse<T> : ApiResponse
{
    public T? Data { get; init; }

    public static ApiResponse<T> Ok(T data, string message = "Success")
        => new() { Success = true,  Message = message, Data = data };

    public new static ApiResponse<T> Fail(string message)
        => new() { Success = false, Message = message, Data = default };
}

public class ApiListResponse<T> : ApiResponse
{
    public IEnumerable<T> Data  { get; init; } = Enumerable.Empty<T>();
    public int            Count { get; init; }

    public static ApiListResponse<T> Ok(IEnumerable<T> items, string message = "Success")
    {
        var list = items.ToList();
        return new() { Success = true, Message = message, Data = list, Count = list.Count };
    }
}
