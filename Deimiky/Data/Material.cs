using System;
using System.Collections.Generic;

namespace MathPlayground.Data
{
    public class Material
    {
        public int Id { get; set; }
        public int OwnerId { get; set; }
        public string Title { get; set; }
        public string Course { get; set; }
        public string Type { get; set; }
        public string YoutubeUrl { get; set; }
        public string OriginalFileName { get; set; }
        public string StoredFileName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class MaterialPreviewSection
    {
        public string Heading { get; set; }
        public string Text { get; set; }
    }

    public class MaterialViewerViewModel
    {
        public string Title { get; set; }
        public string Type { get; set; }
        public string YoutubeEmbedUrl { get; set; }
        public string Message { get; set; }
        public string BackUrl { get; set; }
        public string BackText { get; set; }
        public List<MaterialPreviewSection> Sections { get; set; }
    }
}