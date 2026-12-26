<%@ Language="VBScript" %>
<html>
<body>
<% Dim i
Session("usuario") = "ana" %>
<table>
<% For i = 1 To 2 %>
  <tr>
    <td><%= i %></td>
    <td>texto fixo</td>
  </tr>
<% Next %>
</table>
<%
Server.Execute "simples.asp"
Response.Write "fim"
%>
</body>
</html>
