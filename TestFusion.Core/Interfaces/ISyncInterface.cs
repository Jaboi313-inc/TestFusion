using System;
using System.Collections.Generic;
using System.Text;

namespace TestFusion.Core.Interfaces
{
    public interface ISyncService
    {
        Task<int> RunSync(CancellationToken ct = default, bool automatic = false);
    }
}
