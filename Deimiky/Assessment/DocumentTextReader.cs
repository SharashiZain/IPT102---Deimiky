using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MathPlayground.Data;

namespace MathPlayground.Assessment
{
    public class DocumentTextReader
    {
        private static readonly XNamespace WordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static readonly XNamespace DrawingNamespace = "http://schemas.openxmlformats.org/drawingml/2006/main";

        public string Read(string extension, Stream stream)
        {
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                IEnumerable<ZipArchiveEntry> entries;
                if (extension == ".docx")
                {
                    var document = archive.GetEntry("word/document.xml");
                    if (document == null) throw new InvalidDataException("This Word document could not be read.");
                    entries = new[] { document };
                }
                else if (extension == ".pptx")
                {
                    entries = archive.Entries
                        .Where(e => Regex.IsMatch(e.FullName, @"^ppt/slides/slide\d+\.xml$", RegexOptions.IgnoreCase))
                        .OrderBy(e => SlideNumber(e.FullName))
                        .ToList();
                    if (!entries.Any()) throw new InvalidDataException("This PowerPoint file does not contain readable slides.");
                }
                else
                {
                    throw new InvalidDataException("Only .docx and .pptx files are supported.");
                }

                var text = new StringBuilder();
                foreach (var entry in entries)
                {
                    if (entry.Length > 10 * 1024 * 1024)
                        throw new InvalidDataException("The document contains an unusually large text section.");

                    using (var input = entry.Open())
                    {
                        var xml = XDocument.Load(input);
                        var ns = extension == ".docx" ? WordNamespace : DrawingNamespace;
                        foreach (var item in xml.Descendants(ns + "t"))
                        {
                            if (!string.IsNullOrWhiteSpace(item.Value))
                            {
                                var remaining = 12000 - text.Length;
                                if (remaining <= 0) break;
                                text.Append(item.Value.Substring(0, Math.Min(item.Value.Length, remaining))).Append(' ');
                            }
                            if (text.Length >= 12000) break;
                        }
                    }
                    if (text.Length >= 12000) break;
                }

                return Regex.Replace(text.ToString(), @"\s+", " ").Trim();
            }
        }

        public List<MaterialPreviewSection> ReadSections(string extension, Stream stream)
        {
            var sections = new List<MaterialPreviewSection>();
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                if (extension == ".docx")
                {
                    var document = archive.GetEntry("word/document.xml");
                    if (document == null) throw new InvalidDataException("This Word document could not be read.");
                    using (var input = document.Open())
                    {
                        var xml = XDocument.Load(input);
                        foreach (var paragraph in xml.Descendants(WordNamespace + "p"))
                        {
                            var paragraphText = string.Concat(paragraph.Descendants(WordNamespace + "t").Select(t => t.Value)).Trim();
                            if (!string.IsNullOrWhiteSpace(paragraphText))
                                sections.Add(new MaterialPreviewSection { Text = paragraphText });
                            if (sections.Count >= 2000) break;
                        }
                    }
                }
                else if (extension == ".pptx")
                {
                    var slides = archive.Entries
                        .Where(e => Regex.IsMatch(e.FullName, @"^ppt/slides/slide\d+\.xml$", RegexOptions.IgnoreCase))
                        .OrderBy(e => SlideNumber(e.FullName));
                    foreach (var slide in slides)
                    {
                        if (slide.Length > 10 * 1024 * 1024)
                            throw new InvalidDataException("A PowerPoint slide contains an unusually large text section.");
                        using (var input = slide.Open())
                        {
                            var xml = XDocument.Load(input);
                            var paragraphs = xml.Descendants(DrawingNamespace + "p")
                                .Select(p => string.Concat(p.Descendants(DrawingNamespace + "t").Select(t => t.Value)).Trim())
                                .Where(t => !string.IsNullOrWhiteSpace(t))
                                .ToList();
                            if (paragraphs.Count > 0)
                            {
                                sections.Add(new MaterialPreviewSection
                                {
                                    Heading = "Slide " + SlideNumber(slide.FullName),
                                    Text = string.Join(Environment.NewLine, paragraphs)
                                });
                            }
                        }
                        if (sections.Count >= 200) break;
                    }
                }
                else
                {
                    throw new InvalidDataException("Inline preview supports .docx and .pptx files.");
                }
            }

            return sections;
        }

        private static int SlideNumber(string path)
        {
            var match = Regex.Match(path, @"slide(\d+)\.xml$", RegexOptions.IgnoreCase);
            return match.Success ? int.Parse(match.Groups[1].Value) : int.MaxValue;
        }
    }
}
