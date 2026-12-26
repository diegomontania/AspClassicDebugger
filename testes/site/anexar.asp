<%@ Language="VBScript" %>
<%
Dim anexador
Set anexador = CreateObject("AspClassicDebugger.Anexar")
Response.Write anexador.Situacao()
%>
