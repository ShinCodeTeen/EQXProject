using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Core.Communication.MCProtocol
{
    public class McResult
    {
        public bool IsSuccess { get; init; }
        public int ErrorCode { get; init; }
        public string Message { get; init; } = string.Empty;

        public static McResult Ok() => new() { IsSuccess = true, Message = "Success" };
        public static McResult Fail(string message, int errorCode = -1) => new() { IsSuccess = false, Message = message, ErrorCode = errorCode };
    }

    public class McResult<T>
    {
        public bool IsSuccess { get; init; }
        public int ErrorCode { get; init; }
        public string Message { get; init; } = string.Empty;
        public T? Content { get; init; }

        public static McResult<T> Ok(T content) => new() { IsSuccess = true, Message = "Success", Content = content };
        public static McResult<T> Fail(string message, int errorCode = -1) => new() { IsSuccess = false, Message = message, ErrorCode = errorCode };
    }
}
