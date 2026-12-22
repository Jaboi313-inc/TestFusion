using System;
using System.Collections.Generic;
using System.Text;

namespace TestFusion.Services.Models
{
    public class SiteSettings
    {
        public string BaseUrl { get; set; } = string.Empty;
        public string ReportUrl { get; set; } = string.Empty;
        public string? SessionPath { get; set; }
    }
}
