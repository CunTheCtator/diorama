using System.Text;

namespace Diorama.ReleaseBuilder;

public static class PropertyList
{
    public static byte[] Create(string content) => Encoding.UTF8.GetBytes($"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        {content}
        </plist>

        """.Replace("\r\n", "\n"));
}
