# Security Policy and Threat Model

## Threat Model

`Trysac.LlmFinops` processes untrusted exported LLM usage logs, CSV pricing files, and YAML configuration files.

### Controls

- **No Network or Environment Access**: The library and CLI perform zero network calls and never read environment variables.
- **No Code Execution**: Input logs and configurations are parsed strictly as data; `JsonDocumentOptions.MaxDepth = 16` prevents deep nesting stack overflows.
- **Input Size and Row Limits**: `FinopsParsers.MaxInputCharacters` (`10,000,000`) and `FinopsParsers.MaxRows` (`100,000`) prevent memory exhaustion.
- **Sanitized Error Messages**: `LlmFinopsException` caps error messages at 200 characters and never echoes raw prompt contents or secrets.
