using System;
using System.Collections.Generic;
using System.Text;

namespace localmarket_preordersystem.Application.Common.Models
{
    public sealed record AuthToken(string Value, DateTime ExpiresAtUtc);
}
