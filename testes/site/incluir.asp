<%@ Language="VBScript" %>
<!--#include file="comum.inc"-->
<%
Dim contador, descricao
descricao = "ação"
contador = 41
contador = Somar(contador)
Response.Write "contador=" & contador
%>
