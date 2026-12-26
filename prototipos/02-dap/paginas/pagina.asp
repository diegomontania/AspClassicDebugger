<%@ Language="VBScript" %>
<!--#include file="comum.inc"-->
<%
Dim contador
contador = 41
contador = Somar(contador)
Response.Write "contador=" & contador
Response.Write "fim"
%>
