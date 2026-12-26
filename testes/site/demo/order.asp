<%@ Language="VBScript" %>
<!--#include file="tax.inc"-->
<%
Dim product, price, total

product = "Keyboard"
price = 100
total = AddTax(price)

Response.Write product & ": $" & total
%>
