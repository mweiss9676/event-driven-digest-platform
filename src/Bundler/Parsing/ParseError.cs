namespace Bundler.Parsing;

record ParseError(string FileName, int LineNumber, string RawLine, string Reason);
