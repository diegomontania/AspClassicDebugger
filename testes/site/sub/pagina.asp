<%@ Language="VBScript" %>
<!--#include file="../comum.inc"-->
<!--#include virtual="/lib/externo.inc"-->
<%
Dim total
total = Somar(1)
total = DobrarDuasVezes(total)
Response.Write "total=" & total
%>
