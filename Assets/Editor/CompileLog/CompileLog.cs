using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;

namespace HammerForge.EditorTools
{
    /// 컴파일 에러를 Logs/compile_errors.txt 로 남긴다 (Claude가 읽어서 고치는 용도)
    [InitializeOnLoad]
    static class CompileLog
    {
        static readonly StringBuilder sb = new StringBuilder();

        static CompileLog()
        {
            CompilationPipeline.compilationStarted += _ => sb.Clear();
            CompilationPipeline.assemblyCompilationFinished += (asm, msgs) =>
            {
                foreach (var m in msgs)
                    if (m.type == CompilerMessageType.Error) sb.AppendLine(m.file + ":" + m.line + " " + m.message);
            };
            CompilationPipeline.compilationFinished += _ =>
            {
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/compile_errors.txt", sb.Length == 0 ? "OK " + System.DateTime.Now : sb.ToString());
            };
        }
    }
}
