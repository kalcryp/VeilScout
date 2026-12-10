using System;

namespace VeilScout.Exceptions;

public class MappingException : Exception
{
    public MappingException(string message) : base(message)
    {
    }
}